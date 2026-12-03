#nullable enable

using System.Globalization;
using System.Reflection;
using MigraDoc;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using QRCoder;
using DocColor = MigraDoc.DocumentObjectModel.Color;

namespace Ebadanie.Features.MindColors;

public sealed record SurveyReportPdfScore(
    SurveyColor Color,
    string ColorName,
    int Points,
    double Percentage,
    string Level);

public sealed record SurveyReportPdfRecommendation(
    SurveyColor Color,
    string ColorName,
    string TraitsHeading,
    IReadOnlyList<SurveyRecommendationTrait> Traits,
    string? ReflectionPromptsTitle = null,
    IReadOnlyList<string>? ReflectionPrompts = null);

public sealed record SurveyReportPdfReflection(
    string Title,
    IReadOnlyList<string> Paragraphs);

public sealed record SurveyReportPdfModel(
    string Language,
    string Title,
    string Lead,
    string ResultsTitle,
    string DominantSummary,
    string PointsLabel,
    string PercentageLabel,
    string ChartTitle,
    string RecommendationsTitle,
    string DescriptionsTitle,
    string CallToAction,
    IReadOnlyList<SurveyReportPdfScore> Scores,
    IReadOnlyList<SurveyReportPdfRecommendation> Recommendations,
    SurveyReportPdfReflection? Reflection = null);

public static class SurveyReportPdfModelFactory
{
    public static SurveyReportPdfModel FromCurrent(SurveyFlowState flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        var result = flow.Result
            ?? throw new InvalidOperationException("The survey must be completed before exporting a report.");
        var content = flow.PageContent;
        var recommendations = SurveyRecommendations.Localize(
            SurveyRecommendationSelector.Select(flow),
            flow.Definition,
            content);
        return Create(result, null, content.ColorNames, recommendations, content);
    }

    public static SurveyReportPdfModel FromSnapshot(
        SurveyReportSnapshot snapshot,
        MindColorsPageContent content)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(content);
        if (!string.Equals(snapshot.Language, content.Language, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Saved report content does not match the report language.");
        }
        if (snapshot.Result is null || snapshot.Result.Scores is null)
        {
            throw new InvalidDataException("The saved report has no result scores.");
        }

        var recommendations = snapshot.Recommendations is { Count: > 0 }
            ? snapshot.Recommendations
            : RestoreRecommendations(snapshot, content);
        return Create(snapshot.Result, snapshot.Levels, snapshot.ColorNames, recommendations, content);
    }

    private static SurveyReportPdfModel Create(
        SurveyResult result,
        IReadOnlyDictionary<SurveyColor, SurveyScoreLevel>? savedLevels,
        IReadOnlyDictionary<SurveyColor, string>? savedColorNames,
        IReadOnlyList<SurveyRecommendation> recommendations,
        MindColorsPageContent content)
    {
        var culture = CultureInfo.GetCultureInfo(content.Language);
        var localizer = new SurveyJsonLocalizer(content.PageTexts, culture);
        string GetColorName(SurveyColor color) =>
            savedColorNames is not null &&
            savedColorNames.TryGetValue(color, out var savedName) &&
            !string.IsNullOrWhiteSpace(savedName)
                ? savedName
                : content.ColorNames.TryGetValue(color, out var contentName)
                    ? contentName
                    : color.ToString();

        var scores = result.Scores.Select(score =>
        {
            var level = savedLevels is not null && savedLevels.TryGetValue(score.Color, out var savedLevel)
                ? savedLevel
                : SurveyScoring.GetLevel(score.Percentage);
            return new SurveyReportPdfScore(
                score.Color,
                GetColorName(score.Color),
                score.Points,
                score.Percentage,
                localizer["SurveyScoreLevel", localizer[$"SurveyScoreLevel{level}"].Value].Value);
        }).ToArray();

        var reportRecommendations = recommendations.Select(recommendation => new SurveyReportPdfRecommendation(
            recommendation.Color,
            GetColorName(recommendation.Color),
            recommendation.Weight == 4
                ? localizer["SurveyRecommendationDominantTraits"].Value
                : localizer["SurveyRecommendationTraits", recommendation.Weight].Value,
            recommendation.Traits,
            content.ReportReflection?.ColorPromptsTitle,
            content.ColorReflectionPrompts.TryGetValue(recommendation.Color, out var prompts)
                ? prompts
                : null)).ToArray();

        var dominantSummary = result.DominantColor is SurveyColor dominantColor
            ? localizer["SurveyDominantColor", GetColorName(dominantColor)].Value
            : localizer["SurveyNoDominantColor"].Value;

        return new SurveyReportPdfModel(
            content.Language,
            localizer["SurveyReportPdfTitle"].Value,
            localizer["SurveyReportHeroLead"].Value,
            localizer["SurveyResultsTitle"].Value,
            dominantSummary,
            localizer["SurveyPoints"].Value,
            localizer["SurveyPercentage"].Value,
            localizer["SurveyPercentageChart"].Value,
            localizer["SurveyRecommendationsTitle"].Value,
            localizer["SurveyRecommendationDescriptions"].Value,
            localizer["SurveyReportPdfCallToAction"].Value,
            scores,
            reportRecommendations,
            content.ReportReflection is { } reflection
                ? new SurveyReportPdfReflection(reflection.Title, reflection.Paragraphs)
                : null);
    }

    private static IReadOnlyList<SurveyRecommendation> RestoreRecommendations(
        SurveyReportSnapshot snapshot,
        MindColorsPageContent content)
    {
        if (snapshot.Answers is null)
        {
            throw new InvalidDataException("The saved report has no answers to restore its recommendations.");
        }

        var answers = snapshot.Answers.ToDictionary(answer => answer.RowId, StringComparer.Ordinal);
        var flow = new SurveyFlowState();
        flow.StartOrResume(snapshot.Language, content);
        foreach (var row in content.Definition.Rows)
        {
            if (!answers.TryGetValue(row.Id, out var answer) || !answer.IsConfirmed)
            {
                throw new InvalidDataException("The saved report is missing confirmed answers required for recommendations.");
            }

            flow.Session.SetRanking(row.Id, answer.RankedTraitIds.ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var restoredResult = flow.Result
            ?? throw new InvalidDataException("The saved report answers could not restore a complete result.");
        var savedPoints = snapshot.Result.Scores.ToDictionary(score => score.Color, score => score.Points);
        if (savedPoints.Count != restoredResult.Scores.Count ||
            restoredResult.Scores.Any(score =>
                !savedPoints.TryGetValue(score.Color, out var points) || points != score.Points))
        {
            throw new InvalidDataException("The saved report answers do not match its stored result.");
        }

        return SurveyRecommendations.Localize(
            SurveyRecommendationSelector.Select(flow),
            flow.Definition,
            content);
    }
}

public sealed class SurveyReportPdfService
{
    public const string PublicQuestionnaireUrl = "https://ebadanie.com/mindcolors";
    private const string FontFamily = "Noto Sans";
    private static readonly object FontResolverSync = new();

    public SurveyReportPdfService()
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

    public byte[] Generate(SurveyReportPdfModel report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Scores.Any(score =>
                !double.IsFinite(score.Percentage) || score.Percentage is < 0 or > 100))
        {
            throw new InvalidDataException("Report percentages must be between 0 and 100.");
        }

        var document = new Document();
        var culture = CultureInfo.GetCultureInfo(report.Language);
        document.Info.Title = report.Title;
        var normalStyle = document.Styles[StyleNames.Normal]
            ?? throw new InvalidOperationException("The default PDF style is missing.");
        normalStyle.Font.Name = FontFamily;
        normalStyle.Font.Size = Unit.FromPoint(9);
        normalStyle.ParagraphFormat.LineSpacingRule = LineSpacingRule.OnePtFive;
        var heading1Style = document.Styles[StyleNames.Heading1]
            ?? throw new InvalidOperationException("The first PDF heading style is missing.");
        heading1Style.Font.Name = FontFamily;
        heading1Style.Font.Size = Unit.FromPoint(14);
        heading1Style.Font.Bold = true;
        heading1Style.Font.Color = DocColor.FromRgb(37, 61, 93);
        heading1Style.ParagraphFormat.SpaceBefore = Unit.FromPoint(9);
        heading1Style.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);
        heading1Style.ParagraphFormat.KeepWithNext = true;
        var heading2Style = document.Styles[StyleNames.Heading2]
            ?? throw new InvalidOperationException("The second PDF heading style is missing.");
        heading2Style.Font.Name = FontFamily;
        heading2Style.Font.Size = Unit.FromPoint(11);
        heading2Style.Font.Bold = true;
        heading2Style.Font.Color = DocColor.FromRgb(37, 61, 93);
        heading2Style.ParagraphFormat.KeepWithNext = true;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Portrait;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(2);
        section.PageSetup.RightMargin = Unit.FromCentimeter(2);
        section.PageSetup.TopMargin = Unit.FromCentimeter(2);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(2);

        AddHero(section, report.Title, report.Lead);

        section.AddParagraph(report.ResultsTitle, StyleNames.Heading1);
        var dominant = section.AddParagraph(report.DominantSummary);
        dominant.Format.SpaceAfter = Unit.FromCentimeter(0.25);

        foreach (var score in report.Scores)
        {
            var line = section.AddParagraph();
            line.Format.SpaceAfter = Unit.FromPoint(2);
            line.AddFormattedText(score.ColorName, TextFormat.Bold);
            line.AddText($" — {score.Points} {report.PointsLabel}, {score.Percentage.ToString("0.#", culture)}% ({report.PercentageLabel}); {score.Level}");
        }

        section.AddParagraph(report.ChartTitle, StyleNames.Heading2);
        AddChart(section, report.Scores, culture);

        var recommendationsHeading = section.AddParagraph(report.RecommendationsTitle, StyleNames.Heading1);
        recommendationsHeading.Format.SpaceBefore = Unit.FromPoint(17);
        foreach (var recommendation in report.Recommendations)
        {
            var colorHeading = section.AddParagraph(recommendation.ColorName, StyleNames.Heading2);
            colorHeading.Format.SpaceBefore = Unit.FromPoint(5);
            colorHeading.Format.Font.Color = GetHeadingColor(recommendation.Color);
            colorHeading.Format.KeepWithNext = true;
            AddRecommendationTraits(section, recommendation);
            AddReflectionPrompts(section, recommendation);

            section.AddParagraph(report.DescriptionsTitle, StyleNames.Heading2);
            foreach (var trait in recommendation.Traits)
            {
                var description = section.AddParagraph(trait.Description);
                description.Format.LeftIndent = Unit.FromCentimeter(0.3);
                description.Format.SpaceAfter = Unit.FromPoint(4);
            }
        }

        AddFinalBlocks(section, report);

        var renderer = new PdfDocumentRenderer
        {
            Document = document
        };
        renderer.RenderDocument();
        using var output = new MemoryStream();
        renderer.PdfDocument.Save(output, closeStream: false);
        return output.ToArray();
    }

    private static void AddHero(Section section, string titleText, string leadText)
    {
        if (FitsColumn(titleText, 150) && FitsColumn(leadText, 200))
        {
            var table = CreateColumns(section, 8.5, 8.5);
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            AddIllustration(row.Cells[0].AddParagraph(), "report-hero.png", 7.5);
            FormatTitle(row.Cells[1].AddParagraph(titleText));
            row.Cells[1].AddParagraph(leadText);
        }
        else
        {
            AddIllustration(section.AddParagraph(), "report-hero.png", 7.5);
            var title = section.AddParagraph(titleText);
            FormatTitle(title);
            title.Format.KeepWithNext = true;
            section.AddParagraph(leadText);
        }
    }

    private static void FormatTitle(Paragraph title)
    {
        title.Format.Font.Size = Unit.FromPoint(19);
        title.Format.Font.Bold = true;
        title.Format.Font.Color = DocColor.FromRgb(37, 61, 93);
        title.Format.LineSpacingRule = LineSpacingRule.Single;
        title.Format.SpaceAfter = Unit.FromPoint(4);
    }

    private static void AddRecommendationTraits(Section section, SurveyReportPdfRecommendation recommendation)
    {
        var table = CreateColumns(section, 4.25, 12.75);
        var row = table.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        AddIllustration(row.Cells[0].AddParagraph(),
            $"survey-profile-{recommendation.Color.ToString().ToLowerInvariant()}.png", 3.5);

        var count = 0;
        var remainingBudget = 500;
        if (FitsColumn(recommendation.TraitsHeading, 120))
        {
            row.Cells[1].AddParagraph(recommendation.TraitsHeading);
            foreach (var trait in recommendation.Traits)
            {
                if (count == 8 || !FitsColumn(trait.Text, 100) || trait.Text.Length > remainingBudget)
                {
                    break;
                }

                AddTrait(row.Cells[1].AddParagraph(), trait.Text);
                remainingBudget -= trait.Text.Length;
                count++;
            }
        }

        else
        {
            var heading = section.AddParagraph(recommendation.TraitsHeading);
            heading.Format.KeepWithNext = recommendation.Traits.Count > 0;
        }

        foreach (var trait in recommendation.Traits.Skip(count))
        {
            var paragraph = section.AddParagraph();
            paragraph.Format.LeftIndent = Unit.FromCentimeter(0.3);
            AddTrait(paragraph, trait.Text);
        }
    }

    internal static void AddReflectionPrompts(
        Section section,
        SurveyReportPdfRecommendation recommendation)
    {
        if (string.IsNullOrWhiteSpace(recommendation.ReflectionPromptsTitle) ||
            recommendation.ReflectionPrompts is not { Count: > 0 })
        {
            return;
        }

        var heading = section.AddParagraph(recommendation.ReflectionPromptsTitle, StyleNames.Heading2);
        heading.Format.SpaceBefore = Unit.FromPoint(8);
        var table = section.AddTable();
        table.Borders.Visible = true;
        table.Borders.Color = DocColor.Parse("White");
        table.Borders.Width = Unit.FromPoint(4);
        table.LeftPadding = Unit.FromPoint(4);
        table.RightPadding = Unit.FromPoint(4);
        for (var index = 0; index < 3; index++)
        {
            table.AddColumn(Unit.FromCentimeter(5.4));
        }

        for (var index = 0; index < recommendation.ReflectionPrompts.Count; index += 3)
        {
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            for (var columnIndex = 0; columnIndex < 3; columnIndex++)
            {
                var cell = row.Cells[columnIndex];
                cell.Shading.Color = GetLightColor(recommendation.Color);
                var text = index + columnIndex < recommendation.ReflectionPrompts.Count
                    ? recommendation.ReflectionPrompts[index + columnIndex]
                    : "";
                var paragraph = cell.AddParagraph(text);
                paragraph.Format.Alignment = ParagraphAlignment.Center;
                paragraph.Format.Font.Bold = true;
                paragraph.Format.Font.Color = GetHeadingColor(recommendation.Color);
                paragraph.Format.SpaceBefore = Unit.FromPoint(5);
                paragraph.Format.SpaceAfter = Unit.FromPoint(5);
            }
        }
    }

    private static bool FitsColumn(string text, int maxLength) =>
        text.Length <= maxLength && !text.Contains('\n') && !text.Contains('\r');

    private static Table CreateColumns(Section section, double leftCm, double rightCm)
    {
        var table = section.AddTable();
        table.Borders.Visible = false;
        table.LeftPadding = Unit.Zero;
        table.RightPadding = Unit.Zero;
        table.AddColumn(Unit.FromCentimeter(leftCm));
        table.AddColumn(Unit.FromCentimeter(rightCm));
        return table;
    }

    private static void AddTrait(Paragraph paragraph, string text)
    {
        paragraph.Format.SpaceAfter = Unit.FromPoint(1);
        paragraph.AddFormattedText($"• {text}", TextFormat.Bold);
    }

    private static void AddIllustration(Paragraph paragraph, string fileName, double widthCm)
    {
        var resourceName = $"MindColors.Images.{fileName}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded image resource '{resourceName}' was not found.");
        using var imageBytes = new MemoryStream();
        stream.CopyTo(imageBytes);
        paragraph.Format.Alignment = ParagraphAlignment.Center;
        paragraph.Format.LineSpacingRule = LineSpacingRule.Single;
        var image = paragraph.AddImage($"base64:{Convert.ToBase64String(imageBytes.ToArray())}");
        image.Width = Unit.FromCentimeter(widthCm);
        image.LockAspectRatio = true;
    }

    private static void AddChart(
        Section section,
        IReadOnlyList<SurveyReportPdfScore> scores,
        CultureInfo culture)
    {
        for (var index = 0; index < scores.Count; index++)
        {
            var score = scores[index];
            if (index > 0)
            {
                var gap = section.AddParagraph();
                gap.Format.Font.Size = Unit.FromPoint(1);
                gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
                gap.Format.LineSpacing = Unit.FromPoint(3);
            }

            var table = section.AddTable();
            table.Borders.Visible = false;
            table.AddColumn(Unit.FromCentimeter(3.2));
            const double chartWidthPoints = 311;
            var fillWidth = Math.Clamp(chartWidthPoints * score.Percentage / 100, 0.3, chartWidthPoints - 0.3);
            table.AddColumn(Unit.FromPoint(fillWidth));
            table.AddColumn(Unit.FromPoint(chartWidthPoints - fillWidth));
            table.AddColumn(Unit.FromCentimeter(2.2));
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            row.Cells[0].AddParagraph(score.ColorName).Format.LineSpacingRule = LineSpacingRule.Single;
            row.Cells[1].Shading.Color = GetColor(score.Color);
            row.Cells[2].Shading.Color = DocColor.FromRgb(238, 241, 245);
            row.Cells[1].AddParagraph().Format.LineSpacingRule = LineSpacingRule.Single;
            row.Cells[2].AddParagraph().Format.LineSpacingRule = LineSpacingRule.Single;
            row.Cells[3].AddParagraph($"{score.Percentage.ToString("0.#", culture)}%").Format.LineSpacingRule = LineSpacingRule.Single;
        }
    }

    private static void AddReportReflection(
        Section section,
        SurveyReportPdfReflection? reflection)
    {
        if (reflection is null)
        {
            return;
        }

        var heading = section.AddParagraph(reflection.Title, StyleNames.Heading1);
        heading.Format.SpaceBefore = Unit.FromPoint(18);
        foreach (var text in reflection.Paragraphs)
        {
            var paragraph = section.AddParagraph(text);
            paragraph.Format.SpaceAfter = Unit.FromPoint(7);
        }
    }

    internal static void AddFinalBlocks(Section section, SurveyReportPdfModel report)
    {
        AddReportReflection(section, report.Reflection);
        AddCallToAction(section, report.CallToAction);
    }

    private static void AddCallToAction(Section section, string callToAction)
    {
        var table = section.AddTable();
        table.Borders.Visible = false;
        table.KeepTogether = true;
        table.AddColumn(Unit.FromCentimeter(13.5));
        table.AddColumn(Unit.FromCentimeter(2.5));
        var row = table.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        var callToActionParagraph = row.Cells[0].AddParagraph(callToAction);
        callToActionParagraph.Format.Font.Bold = true;
        var link = row.Cells[0].AddParagraph().AddHyperlink(PublicQuestionnaireUrl, HyperlinkType.Url);
        link.AddText(PublicQuestionnaireUrl);

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(PublicQuestionnaireUrl, QRCodeGenerator.ECCLevel.Q);
        var modules = qrData.ModuleMatrix;
        const int quietZone = 4;
        var sideLength = modules.Count + quietZone * 2;
        var moduleSize = Unit.FromCentimeter(2.2 / sideLength);
        var qrTable = row.Cells[1].Elements.AddTable();
        qrTable.Borders.Visible = false;
        qrTable.Rows.LeftIndent = Unit.Zero;
        qrTable.LeftPadding = Unit.Zero;
        qrTable.RightPadding = Unit.Zero;
        qrTable.TopPadding = Unit.Zero;
        qrTable.BottomPadding = Unit.Zero;
        for (var columnIndex = 0; columnIndex < sideLength; columnIndex++)
        {
            var column = qrTable.AddColumn(moduleSize);
            column.LeftPadding = Unit.Zero;
            column.RightPadding = Unit.Zero;
        }

        for (var rowIndex = 0; rowIndex < sideLength; rowIndex++)
        {
            var qrRow = qrTable.AddRow();
            qrRow.Height = moduleSize;
            qrRow.HeightRule = RowHeightRule.Exactly;
            qrRow.TopPadding = Unit.Zero;
            qrRow.BottomPadding = Unit.Zero;
            for (var columnIndex = 0; columnIndex < sideLength; columnIndex++)
            {
                var moduleRow = rowIndex - quietZone;
                var moduleColumn = columnIndex - quietZone;
                if (moduleRow >= 0 && moduleRow < modules.Count &&
                    moduleColumn >= 0 && moduleColumn < modules.Count &&
                    modules[moduleRow][moduleColumn])
                {
                    qrRow.Cells[columnIndex].Shading.Color = DocColor.FromRgb(0, 0, 0);
                }
            }
        }
    }

    // Median colors sampled from the centers of the four dots in report-hero.png.
    private static DocColor GetColor(SurveyColor color)
    {
        var (red, green, blue) = SurveyColorPalette.GetBarColor(color);
        return DocColor.FromRgb(red, green, blue);
    }

    private static DocColor GetLightColor(SurveyColor color)
    {
        var (red, green, blue) = SurveyColorPalette.GetBarColor(color);
        return DocColor.FromRgb(
            (byte)(red + (255 - red) * 0.82),
            (byte)(green + (255 - green) * 0.82),
            (byte)(blue + (255 - blue) * 0.82));
    }

    private static DocColor GetHeadingColor(SurveyColor color) => color switch
    {
        SurveyColor.Red => DocColor.FromRgb(156, 54, 65),
        SurveyColor.Blue => DocColor.FromRgb(43, 89, 153),
        SurveyColor.Yellow => DocColor.FromRgb(128, 88, 18),
        SurveyColor.Green => DocColor.FromRgb(43, 109, 77),
        _ => throw new ArgumentOutOfRangeException(nameof(color))
    };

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
