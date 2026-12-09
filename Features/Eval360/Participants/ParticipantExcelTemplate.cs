#nullable enable

using MiniExcelLibs;

namespace Ebadanie.Features.Eval360.Participants;

public sealed class ParticipantTemplateRow
{
    [MiniExcelLibs.Attributes.ExcelColumnName("Osoba oceniana")]
    public string AssessedFullName { get; set; } = string.Empty;

    [MiniExcelLibs.Attributes.ExcelColumnName("E-mail osoby ocenianej")]
    public string AssessedEmail { get; set; } = string.Empty;

    [MiniExcelLibs.Attributes.ExcelColumnName("Dział")]
    public string? Department { get; set; }

    [MiniExcelLibs.Attributes.ExcelColumnName("Stanowisko")]
    public string? Position { get; set; }

    [MiniExcelLibs.Attributes.ExcelColumnName("Relacja")]
    public string RelationName { get; set; } = string.Empty;

    [MiniExcelLibs.Attributes.ExcelColumnName("Osoba oceniająca")]
    public string EvaluatorName { get; set; } = string.Empty;

    [MiniExcelLibs.Attributes.ExcelColumnName("E-mail oceniającego")]
    public string EvaluatorEmail { get; set; } = string.Empty;
}

public static class ParticipantExcelTemplate
{
    public const string FileName = "szablon-uczestnicy-ocena360.xlsx";
    public const string SheetName = "Uczestnicy";

    public static IReadOnlyList<ParticipantTemplateRow> ExampleRows { get; } =
    [
        new()
        {
            AssessedFullName = "Jan Kowalski",
            AssessedEmail = "jan.kowalski@firma.pl",
            Department = "Dział Sprzedaży",
            Position = "Specjalista ds. Sprzedaży",
            RelationName = "Samoocena",
            EvaluatorName = "Jan Kowalski",
            EvaluatorEmail = "jan.kowalski@firma.pl"
        },
        new()
        {
            AssessedFullName = "Jan Kowalski",
            AssessedEmail = "jan.kowalski@firma.pl",
            Department = "Dział Sprzedaży",
            Position = "Specjalista ds. Sprzedaży",
            RelationName = "Zwierzchnik",
            EvaluatorName = "Anna Nowak",
            EvaluatorEmail = "anna.nowak@firma.pl"
        },
        new()
        {
            AssessedFullName = "Jan Kowalski",
            AssessedEmail = "jan.kowalski@firma.pl",
            Department = "Dział Sprzedaży",
            Position = "Specjalista ds. Sprzedaży",
            RelationName = "Inna relacja",
            EvaluatorName = "Piotr Wiśniewski",
            EvaluatorEmail = "piotr.wisniewski@firma.pl"
        }
    ];

    public static byte[] BuildTemplateBytes()
    {
        using var stream = new MemoryStream();
        var sheets = new Dictionary<string, object>
        {
            [SheetName] = ExampleRows
        };
        stream.SaveAs(sheets);
        return stream.ToArray();
    }
}

