#nullable enable

using System.Reflection;
using Ebadanie.Features.Eval360.Infrastructure;
using Microsoft.Extensions.Localization;
using MigraDoc;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using DocColor = MigraDoc.DocumentObjectModel.Color;

namespace Ebadanie.Features.Eval360.Portal;

public sealed class PaperSurveyPdfService
{
    private const string FontFamily = "Noto Sans";
    private static readonly object FontResolverSync = new();

    public PaperSurveyPdfService()
    {
        EnsureFontResolver();
    }

    internal static void EnsureFontResolver()
    {
        lock (FontResolverSync)
        {
            if (GlobalFontSettings.FontResolver is null)
            {
                GlobalFontSettings.FontResolver = new NotoSansFontResolver();
            }
            PredefinedFontsAndChars.ErrorFontName = FontFamily;
        }
    }

    public byte[] Generate(
        IReadOnlyList<EvaluationSurveyViewDto> surveys,
        IStringLocalizer<LocalizationResource>? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(surveys);
        if (surveys.Count == 0)
        {
            throw new InvalidOperationException("Brak ankiet do wygenerowania w formacie PDF.");
        }

        var document = new Document();
        document.Info.Title = surveys.Count == 1
            ? (localizer is not null
                ? string.Format(localizer["Eval360PdfDocTitleSingle"], surveys[0].AssessedFullName)
                : $"Ankieta oceny 180/270/360 — {surveys[0].AssessedFullName}")
            : (localizer is not null
                ? localizer["Eval360PdfDocTitleMulti"].Value
                : "Ankiety oceny 180/270/360 — wersja papierowa");

        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontFamily;
        normal.Font.Size = Unit.FromPoint(9);

        var h1 = document.Styles[StyleNames.Heading1]!;
        h1.Font.Name = FontFamily;
        h1.Font.Size = Unit.FromPoint(12);
        h1.Font.Bold = true;
        h1.Font.Color = DocColor.FromRgb(32, 44, 66);
        h1.ParagraphFormat.SpaceBefore = Unit.FromPoint(10);
        h1.ParagraphFormat.SpaceAfter = Unit.FromPoint(3);
        h1.ParagraphFormat.KeepWithNext = true;

        foreach (var survey in surveys)
        {
            AddSurveySection(document, survey, localizer);
        }

        var renderer = new PdfDocumentRenderer
        {
            Document = document
        };
        renderer.RenderDocument();

        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, closeStream: false);
        return stream.ToArray();
    }

    private static void AddSurveySection(
        Document document,
        EvaluationSurveyViewDto survey,
        IStringLocalizer<LocalizationResource>? localizer)
    {
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Portrait;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);

        // Header box: evaluated person + relation with respondent
        var headerTable = section.AddTable();
        headerTable.Borders.Width = 0.75;
        headerTable.Borders.Color = DocColor.FromRgb(180, 198, 231);
        headerTable.Shading.Color = DocColor.FromRgb(242, 245, 255);
        var col0 = headerTable.AddColumn(Unit.FromCentimeter(17.8));
        col0.LeftPadding = Unit.FromPoint(10);
        col0.RightPadding = Unit.FromPoint(10);

        var headerRow = headerTable.AddRow();
        headerRow.TopPadding = Unit.FromPoint(8);
        headerRow.BottomPadding = Unit.FromPoint(8);

        var cell = headerRow.Cells[0];
        var titlePara = cell.AddParagraph(localizer is not null
            ? localizer["Eval360PdfHeaderTitle"].Value
            : "Ankieta oceny 180/270/360 — wersja papierowa");
        titlePara.Format.Font.Size = Unit.FromPoint(14);
        titlePara.Format.Font.Bold = true;
        titlePara.Format.Font.Color = DocColor.FromRgb(32, 44, 66);
        titlePara.Format.SpaceAfter = Unit.FromPoint(6);

        var assessedPara = cell.AddParagraph();
        assessedPara.AddFormattedText(
            localizer is not null ? localizer["Eval360PdfAssessedLabel"].Value : "Osoba oceniana: ",
            TextFormat.Bold);
        assessedPara.AddText(survey.AssessedFullName);
        if (!string.IsNullOrWhiteSpace(survey.Department) || !string.IsNullOrWhiteSpace(survey.Position))
        {
            var details = string.Join(" · ", new[] { survey.Department, survey.Position }.Where(s => !string.IsNullOrWhiteSpace(s)));
            assessedPara.AddText($" ({details})");
        }
        assessedPara.Format.SpaceAfter = Unit.FromPoint(3);

        var relationPara = cell.AddParagraph();
        relationPara.AddFormattedText(
            localizer is not null ? localizer["Eval360PdfRelationLabel"].Value : "Relacja z osobą oceniającą: ",
            TextFormat.Bold);
        relationPara.AddText(survey.RelationName);

        var specialOptions = survey.RatingOptions.Where(o => o.Kind != RatingLevelKind.Standard).ToList();
        var standardOptions = survey.RatingOptions.Where(o => o.Kind == RatingLevelKind.Standard).ToList();
        var hasSpacer = specialOptions.Count > 0 && standardOptions.Count > 0;
        var orderedOptions = specialOptions.Concat(standardOptions).ToList();

        // Scale legend
        var legendPara = section.AddParagraph();
        legendPara.Format.SpaceBefore = Unit.FromPoint(8);
        legendPara.Format.SpaceAfter = Unit.FromPoint(4);
        legendPara.AddFormattedText(
            localizer is not null ? localizer["Eval360PdfScaleLegend"].Value : "Skala ocen (zaznacz jedno pole X w każdym wierszu): ",
            TextFormat.Bold);
        legendPara.AddText(string.Join("  |  ", orderedOptions.Select(o => $"{o.Value} – {o.Label}")));
        legendPara.Format.Font.Size = Unit.FromPoint(8);
        legendPara.Format.Font.Color = DocColor.FromRgb(66, 66, 66);

        // Competencies and behaviors
        var optionCount = Math.Max(1, orderedOptions.Count);
        var spacerCm = hasSpacer ? 0.25 : 0.0;
        var optionColCm = Math.Min(1.0, (6.2 - spacerCm) / optionCount);
        var optionColWidth = Unit.FromCentimeter(optionColCm);
        var lpColWidth = Unit.FromCentimeter(0.75);
        var behaviorColWidth = Unit.FromCentimeter(17.8 - 0.75 - spacerCm - optionColCm * optionCount);

        foreach (var competency in survey.Competencies)
        {
            var heading = section.AddParagraph(competency.Name, StyleNames.Heading1);
            if (!string.IsNullOrWhiteSpace(competency.Description))
            {
                var desc = section.AddParagraph(competency.Description);
                desc.Format.Font.Size = Unit.FromPoint(8.5);
                desc.Format.Font.Color = DocColor.FromRgb(89, 99, 110);
                desc.Format.SpaceAfter = Unit.FromPoint(4);
                desc.Format.KeepWithNext = true;
            }

            var table = section.AddTable();
            table.Borders.Width = 0.5;
            table.Borders.Color = DocColor.FromRgb(208, 215, 222);
            table.AddColumn(lpColWidth);
            table.AddColumn(behaviorColWidth);
            foreach (var _ in specialOptions)
            {
                var col = table.AddColumn(optionColWidth);
                col.Format.Alignment = ParagraphAlignment.Center;
            }
            if (hasSpacer)
            {
                table.AddColumn(Unit.FromCentimeter(spacerCm));
            }
            foreach (var _ in standardOptions)
            {
                var col = table.AddColumn(optionColWidth);
                col.Format.Alignment = ParagraphAlignment.Center;
            }

            var headRow = table.AddRow();
            headRow.HeadingFormat = true;
            headRow.Shading.Color = DocColor.FromRgb(245, 247, 250);
            headRow.TopPadding = Unit.FromPoint(4);
            headRow.BottomPadding = Unit.FromPoint(4);
            headRow.Cells[0].AddParagraph(localizer is not null ? localizer["Eval360PdfColNo"].Value : "Lp.").Format.Font.Bold = true;
            headRow.Cells[1].AddParagraph(localizer is not null ? localizer["Eval360PdfColBehavior"].Value : "Zachowanie").Format.Font.Bold = true;

            var colIndex = 2;
            foreach (var opt in specialOptions)
            {
                var headerCell = headRow.Cells[colIndex++];
                headerCell.Shading.Color = DocColor.FromRgb(218, 222, 228);
                var p = headerCell.AddParagraph(opt.Value.ToString());
                p.Format.Font.Bold = true;
                p.Format.Alignment = ParagraphAlignment.Center;
            }
            if (hasSpacer)
            {
                var spacerHeader = headRow.Cells[colIndex++];
                spacerHeader.Shading.Color = DocColor.FromRgb(255, 255, 255);
                spacerHeader.Borders.Top.Visible = false;
                spacerHeader.Borders.Bottom.Visible = false;
            }
            foreach (var opt in standardOptions)
            {
                var p = headRow.Cells[colIndex++].AddParagraph(opt.Value.ToString());
                p.Format.Font.Bold = true;
                p.Format.Alignment = ParagraphAlignment.Center;
            }

            for (var bIdx = 0; bIdx < competency.Behaviors.Count; bIdx++)
            {
                var behavior = competency.Behaviors[bIdx];
                var row = table.AddRow();
                row.TopPadding = Unit.FromPoint(4);
                row.BottomPadding = Unit.FromPoint(4);
                row.VerticalAlignment = VerticalAlignment.Center;

                row.Cells[0].AddParagraph((bIdx + 1).ToString()).Format.Alignment = ParagraphAlignment.Center;
                row.Cells[1].AddParagraph(behavior.Description);

                var cIdx = 2;
                foreach (var _ in specialOptions)
                {
                    var optCell = row.Cells[cIdx++];
                    optCell.Shading.Color = DocColor.FromRgb(232, 235, 240);
                    var box = optCell.AddParagraph("[  ]");
                    box.Format.Alignment = ParagraphAlignment.Center;
                    box.Format.Font.Size = Unit.FromPoint(9);
                }
                if (hasSpacer)
                {
                    var spacerCell = row.Cells[cIdx++];
                    spacerCell.Shading.Color = DocColor.FromRgb(255, 255, 255);
                    spacerCell.Borders.Top.Visible = false;
                    spacerCell.Borders.Bottom.Visible = false;
                }
                foreach (var _ in standardOptions)
                {
                    var box = row.Cells[cIdx++].AddParagraph("[  ]");
                    box.Format.Alignment = ParagraphAlignment.Center;
                    box.Format.Font.Size = Unit.FromPoint(9);
                }
            }
        }

        // Qualitative assessment section
        section.AddParagraph(
            localizer is not null ? localizer["Eval360FormQualitativeHeading"].Value : "Ocena jakościowa",
            StyleNames.Heading1);
        AddQualitativeBox(section, localizer is not null ? localizer["Eval360FormStrengthsLabel"].Value : "Silne strony");
        AddQualitativeBox(section, localizer is not null ? localizer["Eval360FormDevAreasLabel"].Value : "Obszary rozwojowe");
    }

    private static void AddQualitativeBox(Section section, string title)
    {
        var boxTable = section.AddTable();
        boxTable.Borders.Width = 0.5;
        boxTable.Borders.Color = DocColor.FromRgb(208, 215, 222);
        var col = boxTable.AddColumn(Unit.FromCentimeter(17.8));
        col.LeftPadding = Unit.FromPoint(8);
        col.RightPadding = Unit.FromPoint(8);

        var titleRow = boxTable.AddRow();
        titleRow.Shading.Color = DocColor.FromRgb(245, 247, 250);
        titleRow.TopPadding = Unit.FromPoint(4);
        titleRow.BottomPadding = Unit.FromPoint(4);
        titleRow.Cells[0].AddParagraph(title).Format.Font.Bold = true;

        var bodyRow = boxTable.AddRow();
        bodyRow.Height = Unit.FromCentimeter(2.4);
        bodyRow.HeightRule = RowHeightRule.AtLeast;
        bodyRow.Cells[0].AddParagraph(string.Empty);

        var spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = Unit.FromPoint(4);
    }

    private sealed class NotoSansFontResolver : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
        {
            if (!string.Equals(familyName, FontFamily, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new FontResolverInfo(bold ? "NotoSans-Bold" : "NotoSans-Regular", false, italic);
        }

        public byte[]? GetFont(string faceName)
        {
            var resourceName = faceName switch
            {
                "NotoSans-Regular" => "Ebadanie.Features.MindColors.Fonts.NotoSans-Regular.ttf",
                "NotoSans-Bold" => "Ebadanie.Features.MindColors.Fonts.NotoSans-Bold.ttf",
                _ => null
            };
            if (resourceName is null)
            {
                return null;
            }

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded font resource '{resourceName}' was not found.");
            using var font = new MemoryStream();
            stream.CopyTo(font);
            return font.ToArray();
        }
    }
}
