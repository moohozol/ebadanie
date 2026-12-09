#nullable enable

using System.ComponentModel.DataAnnotations;
using Ebadanie.Features.Eval360.Infrastructure;
using Microsoft.EntityFrameworkCore;
using MiniExcelLibs;

namespace Ebadanie.Features.Eval360.Participants;

public sealed record ParticipantImportResult(
    bool IsSuccess,
    int AddedParticipants,
    int AddedEvaluators,
    int SkippedDuplicates,
    IReadOnlyList<string> Errors)
{
    public static ParticipantImportResult Success(int addedParticipants, int addedEvaluators, int skippedDuplicates = 0) =>
        new(true, addedParticipants, addedEvaluators, skippedDuplicates, []);

    public static ParticipantImportResult Failure(IReadOnlyList<string> errors) =>
        new(false, 0, 0, 0, errors);
}

public sealed class ParticipantExcelImporter(IEval360DbContextFactory dbFactory)
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private static readonly string[] RequiredColumns =
    [
        "Osoba oceniana",
        "E-mail osoby ocenianej",
        "Relacja",
        "Osoba oceniająca",
        "E-mail oceniającego"
    ];

    public async Task<ParticipantImportResult> ImportAsync(
        Stream excelStream,
        CancellationToken cancellationToken = default)
    {
        if (excelStream is null || !excelStream.CanRead)
        {
            return ParticipantImportResult.Failure(["Nie udało się odczytać pliku Excel."]);
        }

        using var buffer = new MemoryStream();
        await excelStream.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            return ParticipantImportResult.Failure(["Przesłany plik Excel jest pusty."]);
        }

        List<string> sheetNames;
        try
        {
            buffer.Position = 0;
            sheetNames = buffer.GetSheetNames();
        }
        catch (Exception)
        {
            return ParticipantImportResult.Failure(["Nieprawidłowy format pliku. Prześlij poprawny plik .xlsx zgodny z szablonem."]);
        }

        if (sheetNames.Count == 0)
        {
            return ParticipantImportResult.Failure(["Plik Excel nie zawiera żadnych arkuszy."]);
        }

        var targetSheet = sheetNames.FirstOrDefault(s =>
            string.Equals(s, ParticipantExcelTemplate.SheetName, StringComparison.OrdinalIgnoreCase))
            ?? sheetNames[0];

        buffer.Position = 0;
        var columns = buffer.GetColumns(useHeaderRow: true, sheetName: targetSheet)?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var missingColumns = RequiredColumns.Where(c => !columns.Contains(c)).ToList();
        if (missingColumns.Count > 0)
        {
            return ParticipantImportResult.Failure([
                $"Brak wymaganych kolumn w arkuszu „{targetSheet}”: {string.Join(", ", missingColumns)}."
            ]);
        }

        buffer.Position = 0;
        var rawRows = buffer.Query<ParticipantTemplateRow>(sheetName: targetSheet).ToList();

        var parsedRows = new List<(int RowNumber, ParticipantTemplateRow Row)>();
        for (var i = 0; i < rawRows.Count; i++)
        {
            var row = rawRows[i];
            if (IsRowEmpty(row))
            {
                continue;
            }
            parsedRows.Add((i + 2, row));
        }

        if (parsedRows.Count == 0)
        {
            return ParticipantImportResult.Failure(["Arkusz nie zawiera żadnych wierszy z danymi do zaimportowania."]);
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var relations = await db.Relations
            .Include(r => r.Translations)
            .ToListAsync(cancellationToken);

        var relationByName = new Dictionary<string, Relation>(StringComparer.OrdinalIgnoreCase);
        foreach (var relation in relations)
        {
            foreach (var translation in relation.Translations)
            {
                if (!string.IsNullOrWhiteSpace(translation.Name))
                {
                    relationByName.TryAdd(translation.Name.Trim(), relation);
                }
            }
        }

        var existingParticipants = await db.AssessedParticipants
            .Include(p => p.Evaluators)
                .ThenInclude(e => e.Relation)
            .ToListAsync(cancellationToken);

        var participantByEmail = existingParticipants
            .Where(p => !string.IsNullOrWhiteSpace(p.Email))
            .ToDictionary(p => p.Email!, StringComparer.OrdinalIgnoreCase);

        var participantWithoutEmailByName = existingParticipants
            .Where(p => string.IsNullOrWhiteSpace(p.Email))
            .GroupBy(p => p.FullName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var errors = new List<string>();
        var fileParticipantNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var fileAssignments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fileSelfCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var skippedDuplicates = 0;

        var validatedEntries = new List<(ParticipantTemplateRow Row, Relation Relation, string? AssessedEmail, string? EvaluatorEmail)>();

        foreach (var (rowNumber, row) in parsedRows)
        {
            var assessedName = row.AssessedFullName?.Trim() ?? string.Empty;
            var assessedEmail = string.IsNullOrWhiteSpace(row.AssessedEmail) ? null : row.AssessedEmail.Trim().ToLowerInvariant();
            var department = string.IsNullOrWhiteSpace(row.Department) ? null : row.Department.Trim();
            var position = string.IsNullOrWhiteSpace(row.Position) ? null : row.Position.Trim();
            var relationName = row.RelationName?.Trim() ?? string.Empty;
            var evaluatorName = row.EvaluatorName?.Trim() ?? string.Empty;
            var evaluatorEmail = string.IsNullOrWhiteSpace(row.EvaluatorEmail) ? null : row.EvaluatorEmail.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(assessedName))
            {
                errors.Add($"Wiersz {rowNumber}: pole „Osoba oceniana” jest wymagane.");
            }
            else if (assessedName.Length > 150)
            {
                errors.Add($"Wiersz {rowNumber}: „Osoba oceniana” może mieć maksymalnie 150 znaków.");
            }

            if (assessedEmail is not null && (!EmailValidator.IsValid(assessedEmail) || assessedEmail.Length > 254))
            {
                errors.Add($"Wiersz {rowNumber}: nieprawidłowy „E-mail osoby ocenianej” ({assessedEmail}).");
            }

            if (department is { Length: > 150 })
            {
                errors.Add($"Wiersz {rowNumber}: „Dział” może mieć maksymalnie 150 znaków.");
            }

            if (position is { Length: > 150 })
            {
                errors.Add($"Wiersz {rowNumber}: „Stanowisko” może mieć maksymalnie 150 znaków.");
            }

            if (string.IsNullOrWhiteSpace(evaluatorName))
            {
                errors.Add($"Wiersz {rowNumber}: pole „Osoba oceniająca” jest wymagane.");
            }
            else if (evaluatorName.Length > 150)
            {
                errors.Add($"Wiersz {rowNumber}: „Osoba oceniająca” może mieć maksymalnie 150 znaków.");
            }

            if (evaluatorEmail is not null && (!EmailValidator.IsValid(evaluatorEmail) || evaluatorEmail.Length > 254))
            {
                errors.Add($"Wiersz {rowNumber}: nieprawidłowy „E-mail oceniającego” ({evaluatorEmail}).");
            }

            Relation? relation = null;
            if (string.IsNullOrWhiteSpace(relationName))
            {
                errors.Add($"Wiersz {rowNumber}: pole „Relacja” jest wymagane.");
            }
            else if (!relationByName.TryGetValue(relationName, out relation))
            {
                errors.Add($"Wiersz {rowNumber}: nieznana relacja „{relationName}”.");
            }

            if (assessedEmail is not null && !string.IsNullOrEmpty(assessedName))
            {
                if (fileParticipantNames.TryGetValue(assessedEmail, out var previousName)
                    && !string.Equals(previousName, assessedName, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Wiersz {rowNumber}: niespójne imię i nazwisko dla adresu „{assessedEmail}” („{previousName}” vs „{assessedName}”).");
                }
                else
                {
                    fileParticipantNames[assessedEmail] = assessedName;
                }
            }

            if (relation is not null && !string.IsNullOrEmpty(assessedName) && !string.IsNullOrEmpty(evaluatorName))
            {
                var participantKey = assessedEmail is not null ? $"email:{assessedEmail}" : $"name:{assessedName}";
                var evaluatorKey = evaluatorEmail is not null ? $"email:{evaluatorEmail}" : $"name:{evaluatorName}";
                var assignmentKey = $"{participantKey}|{relation.Id}|{evaluatorKey}";
                if (!fileAssignments.Add(assignmentKey))
                {
                    skippedDuplicates++;
                    continue;
                }

                var existingParticipant = assessedEmail is not null
                    ? participantByEmail.GetValueOrDefault(assessedEmail)
                    : participantWithoutEmailByName.GetValueOrDefault(assessedName);

                if (existingParticipant is not null)
                {
                    var alreadyAssigned = evaluatorEmail is not null
                        ? existingParticipant.Evaluators.Any(e =>
                            !e.IsDeleted
                            && e.RelationId == relation.Id
                            && string.Equals(e.EvaluatorEmail, evaluatorEmail, StringComparison.OrdinalIgnoreCase))
                        : existingParticipant.Evaluators.Any(e =>
                            !e.IsDeleted
                            && e.RelationId == relation.Id
                            && string.IsNullOrWhiteSpace(e.EvaluatorEmail)
                            && string.Equals(e.EvaluatorName, evaluatorName, StringComparison.OrdinalIgnoreCase));

                    if (alreadyAssigned)
                    {
                        skippedDuplicates++;
                        continue;
                    }

                    if (relation.IsSelfEsteem && existingParticipant.Evaluators.Any(e => !e.IsDeleted && e.Relation.IsSelfEsteem))
                    {
                        errors.Add($"Wiersz {rowNumber}: osoba „{assessedEmail ?? assessedName}” ma już przypisaną samoocenę.");
                    }
                }

                if (relation.IsSelfEsteem)
                {
                    fileSelfCounts[participantKey] = fileSelfCounts.GetValueOrDefault(participantKey) + 1;
                    if (fileSelfCounts[participantKey] > 1)
                    {
                        errors.Add($"Wiersz {rowNumber}: osoba „{assessedEmail ?? assessedName}” może mieć tylko jedną samoocenę w pliku.");
                    }
                }

                validatedEntries.Add((row, relation, assessedEmail, evaluatorEmail));
            }
        }

        if (errors.Count > 0)
        {
            return ParticipantImportResult.Failure(errors);
        }

        var nextParticipantOrder = existingParticipants.Count == 0
            ? 1
            : existingParticipants.Max(p => p.DisplayOrder) + 1;

        var addedParticipants = 0;
        var addedEvaluators = 0;

        foreach (var (row, relation, assessedEmail, evaluatorEmail) in validatedEntries)
        {
            var assessedName = row.AssessedFullName.Trim();
            var participant = assessedEmail is not null
                ? participantByEmail.GetValueOrDefault(assessedEmail)
                : participantWithoutEmailByName.GetValueOrDefault(assessedName);

            if (participant is null)
            {
                participant = new AssessedParticipant
                {
                    Id = Guid.NewGuid(),
                    DisplayOrder = nextParticipantOrder++,
                    FullName = assessedName,
                    Email = assessedEmail,
                    Department = string.IsNullOrWhiteSpace(row.Department) ? null : row.Department.Trim(),
                    Position = string.IsNullOrWhiteSpace(row.Position) ? null : row.Position.Trim()
                };
                db.AssessedParticipants.Add(participant);
                if (assessedEmail is not null)
                {
                    participantByEmail[assessedEmail] = participant;
                }
                else
                {
                    participantWithoutEmailByName[assessedName] = participant;
                }
                addedParticipants++;
            }

            var nextEvaluatorOrder = participant.Evaluators.Count == 0
                ? 1
                : participant.Evaluators.Max(e => e.DisplayOrder) + 1;

            var evaluator = new ParticipantEvaluator
            {
                Id = Guid.NewGuid(),
                AssessedParticipantId = participant.Id,
                RelationId = relation.Id,
                DisplayOrder = nextEvaluatorOrder,
                EvaluatorName = row.EvaluatorName.Trim(),
                EvaluatorEmail = evaluatorEmail
            };
            participant.Evaluators.Add(evaluator);
            addedEvaluators++;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ParticipantImportResult.Success(addedParticipants, addedEvaluators, skippedDuplicates);
    }

    private static bool IsRowEmpty(ParticipantTemplateRow row) =>
        string.IsNullOrWhiteSpace(row.AssessedFullName)
        && string.IsNullOrWhiteSpace(row.AssessedEmail)
        && string.IsNullOrWhiteSpace(row.Department)
        && string.IsNullOrWhiteSpace(row.Position)
        && string.IsNullOrWhiteSpace(row.RelationName)
        && string.IsNullOrWhiteSpace(row.EvaluatorName)
        && string.IsNullOrWhiteSpace(row.EvaluatorEmail);
}
