#nullable enable

using System.Globalization;
using Ebadanie.Features.Eval360.Portal;
using Microsoft.Extensions.Localization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using DocColor = MigraDoc.DocumentObjectModel.Color;

namespace Ebadanie.Features.Eval360.Reports;

public sealed class ReportPdfService
{
    private const string FontFamily = "Noto Sans";

    public ReportPdfService()
    {
        PaperSurveyPdfService.EnsureFontResolver();
    }

    public byte[] Generate(Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(report);

        var document = new Document();
        document.Info.Title = report.IsGroupReport
            ? (localizer is not null
                ? string.Format(localizer["Eval360ReportPdfTitleGroup"], report.SelectedParticipants.Count)
                : $"Raport grupowy 180/270/360 ({report.SelectedParticipants.Count} osób)")
            : (localizer is not null
                ? string.Format(localizer["Eval360ReportPdfTitleSingle"], report.SelectedParticipants[0].FullName)
                : $"Raport oceny 180/270/360 — {report.SelectedParticipants[0].FullName}");

        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontFamily;
        normal.Font.Size = Unit.FromPoint(9);

        var h1 = document.Styles[StyleNames.Heading1]!;
        h1.Font.Name = FontFamily;
        h1.Font.Size = Unit.FromPoint(12);
        h1.Font.Bold = true;
        h1.Font.Color = DocColor.FromRgb(32, 44, 66);
        h1.ParagraphFormat.SpaceBefore = Unit.FromPoint(12);
        h1.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);
        h1.ParagraphFormat.KeepWithNext = true;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Portrait;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.5);

        AddHeaderBox(section, report, localizer);
        AddEnvironmentVsSelfSection(section, report, localizer);
        AddPerceptualPositionsSection(section, report, localizer);
        AddCompetenciesAndBehaviorsSection(section, report, localizer);
        AddQualitativeSection(section, report, localizer);

        var renderer = new PdfDocumentRenderer
        {
            Document = document
        };
        renderer.RenderDocument();

        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, closeStream: false);
        return stream.ToArray();
    }

    private static void AddHeaderBox(Section section, Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer)
    {
        var headerTable = section.AddTable();
        headerTable.Borders.Width = 0.75;
        headerTable.Borders.Color = DocColor.FromRgb(180, 198, 231);
        headerTable.Shading.Color = DocColor.FromRgb(242, 245, 255);
        var col = headerTable.AddColumn(Unit.FromCentimeter(18.0));
        col.LeftPadding = Unit.FromPoint(10);
        col.RightPadding = Unit.FromPoint(10);

        var row = headerTable.AddRow();
        row.TopPadding = Unit.FromPoint(8);
        row.BottomPadding = Unit.FromPoint(8);

        var cell = row.Cells[0];
        var titlePara = cell.AddParagraph(report.IsGroupReport
            ? (localizer is not null
                ? string.Format(localizer["Eval360ReportPdfTitleGroup"], report.SelectedParticipants.Count)
                : $"Raport grupowy oceny 180/270/360 ({report.SelectedParticipants.Count} osób)")
            : (localizer is not null
                ? string.Format(localizer["Eval360ReportPdfTitleSingle"], report.SelectedParticipants[0].FullName)
                : $"Raport indywidualny oceny 180/270/360 — {report.SelectedParticipants[0].FullName}"));
        titlePara.Format.Font.Size = Unit.FromPoint(13.5);
        titlePara.Format.Font.Bold = true;
        titlePara.Format.Font.Color = DocColor.FromRgb(32, 44, 66);
        titlePara.Format.SpaceAfter = Unit.FromPoint(4);

        var peoplePara = cell.AddParagraph();
        peoplePara.AddFormattedText(localizer is not null ? localizer["Eval360ReportPdfScopeLabel"].Value : "Zakres raportu: ", TextFormat.Bold);
        peoplePara.AddText(string.Join(", ", report.SelectedParticipants.Select(p =>
            string.IsNullOrWhiteSpace(p.Department) ? p.FullName : $"{p.FullName} ({p.Department})")));
        peoplePara.Format.Font.Size = Unit.FromPoint(8.5);

        var heroSpacer = section.AddParagraph();
        heroSpacer.Format.SpaceAfter = Unit.FromPoint(5);

        var kpiTable = section.AddTable();
        kpiTable.Borders.Width = 0.6;
        kpiTable.Borders.Color = DocColor.FromRgb(180, 198, 231);
        kpiTable.Shading.Color = DocColor.FromRgb(250, 251, 255);
        for (var c = 0; c < 5; c++)
        {
            var kCol = kpiTable.AddColumn(Unit.FromCentimeter(3.6));
            kCol.LeftPadding = Unit.FromPoint(6);
            kCol.RightPadding = Unit.FromPoint(6);
        }

        var kpiRow = kpiTable.AddRow();
        kpiRow.TopPadding = Unit.FromPoint(7);
        kpiRow.BottomPadding = Unit.FromPoint(7);
        kpiRow.VerticalAlignment = VerticalAlignment.Center;

        AddHeroKpiCell(
            kpiRow.Cells[0],
            localizer is not null ? localizer["Eval360ReportPdfKpiEnv"].Value : "ŚREDNIA OTOCZENIA",
            FormatScore(report.EnvironmentAverage),
            localizer is not null ? string.Format(localizer["Eval360ReportStatEnvMeta"], report.EnvironmentAnswersCount) : $"{report.EnvironmentAnswersCount} ocen (bez samooceny)",
            DocColor.FromRgb(0, 120, 212));

        AddHeroKpiCell(
            kpiRow.Cells[1],
            localizer is not null ? localizer["Eval360ReportPdfKpiSelf"].Value : "SAMOOCENA",
            FormatScore(report.SelfAssessmentAverage),
            localizer is not null ? string.Format(localizer["Eval360ReportStatSelfMeta"], report.SelfAssessmentAnswersCount) : $"{report.SelfAssessmentAnswersCount} ocen własnych",
            DocColor.FromRgb(14, 112, 14));

        AddHeroKpiCell(
            kpiRow.Cells[2],
            localizer is not null ? localizer["Eval360ReportPdfKpiGap"].Value : "RÓŻNICA",
            FormatGap(report.EnvironmentAverage, report.SelfAssessmentAverage),
            localizer is not null ? localizer["Eval360ReportPdfKpiGapSub"].Value : "Otoczenie − Samoocena",
            DocColor.FromRgb(32, 44, 66));

        AddHeroKpiCell(
            kpiRow.Cells[3],
            localizer is not null ? localizer["Eval360ReportPdfKpiDone"].Value : "UKOŃCZONE",
            $"{report.CompletedSurveysCount}/{report.TotalSurveysCount}",
            localizer is not null ? localizer["Eval360ReportPdfKpiDoneSub"].Value : "kwestionariusze",
            DocColor.FromRgb(32, 44, 66));

        AddHeroKpiCell(
            kpiRow.Cells[4],
            localizer is not null ? localizer["Eval360ReportPdfKpiSpec"].Value : "ODMOWY / BRAK OBS.",
            $"{report.RefusalCount}/{report.UnableToObserveCount}",
            localizer is not null ? localizer["Eval360ReportStatSpecialMeta"].Value : "wyłączone ze średniej",
            DocColor.FromRgb(32, 44, 66));
    }

    private static void AddHeroKpiCell(
        Cell cell,
        string label,
        string value,
        string sublabel,
        DocColor valueColor)
    {
        var lblP = cell.AddParagraph(label);
        lblP.Format.Font.Size = Unit.FromPoint(7);
        lblP.Format.Font.Bold = true;
        lblP.Format.Font.Color = DocColor.FromRgb(89, 99, 110);
        lblP.Format.Alignment = ParagraphAlignment.Center;
        lblP.Format.SpaceAfter = Unit.FromPoint(2);

        var valP = cell.AddParagraph(value);
        valP.Format.Font.Size = Unit.FromPoint(16);
        valP.Format.Font.Bold = true;
        valP.Format.Font.Color = valueColor;
        valP.Format.Alignment = ParagraphAlignment.Center;
        valP.Format.SpaceAfter = Unit.FromPoint(2);

        var subP = cell.AddParagraph(sublabel);
        subP.Format.Font.Size = Unit.FromPoint(7);
        subP.Format.Font.Color = DocColor.FromRgb(89, 99, 110);
        subP.Format.Alignment = ParagraphAlignment.Center;
    }

    private static void AddEnvironmentVsSelfSection(Section section, Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer)
    {
        section.AddParagraph(
            localizer is not null ? localizer["Eval360ReportComparisonHeading"].Value : "Porównanie: Średnia otoczenia vs Samoocena",
            StyleNames.Heading1);

        var note = section.AddParagraph(localizer is not null
            ? string.Format(localizer["Eval360ReportComparisonSubtitle"], report.MaxStandardRatingValue)
            : $"Średnia otoczenia obejmuje wszystkie relacje poza samooceną (skala 1–{report.MaxStandardRatingValue}).");
        note.Format.Font.Size = Unit.FromPoint(8);
        note.Format.Font.Color = DocColor.FromRgb(89, 99, 110);
        note.Format.SpaceAfter = Unit.FromPoint(4);

        var envLabel = localizer is not null ? localizer["Eval360ReportChartEnvLabel"].Value : "Otoczenie";
        var selfLabel = localizer is not null ? localizer["Eval360ReportColSelf"].Value : "Samoocena";

        AddBarComparisonRow(
            section,
            localizer is not null ? localizer["Eval360ReportChartTotalAll"].Value : "Ogółem (wszystkie kompetencje)",
            $"Δ {FormatGap(report.EnvironmentAverage, report.SelfAssessmentAverage)}",
            [
                (envLabel, report.EnvironmentAverage, DocColor.FromRgb(0, 120, 212)),
                (selfLabel, report.SelfAssessmentAverage, DocColor.FromRgb(14, 112, 14))
            ],
            report.MaxStandardRatingValue,
            highlightSummary: true);

        foreach (var comp in report.Competencies)
        {
            AddBarComparisonRow(
                section,
                comp.Name,
                $"Δ {FormatGap(comp.EnvironmentAverage, comp.SelfAssessmentAverage)}",
                [
                    (envLabel, comp.EnvironmentAverage, DocColor.FromRgb(0, 120, 212)),
                    (selfLabel, comp.SelfAssessmentAverage, DocColor.FromRgb(14, 112, 14))
                ],
                report.MaxStandardRatingValue,
                highlightSummary: false);
        }
    }

    private static void AddPerceptualPositionsSection(Section section, Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer)
    {
        section.AddParagraph(
            localizer is not null ? localizer["Eval360ReportPositionsHeading"].Value : "Podsumowanie według pozycji percepcyjnych",
            StyleNames.Heading1);

        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.Borders.Color = DocColor.FromRgb(208, 215, 222);
        table.AddColumn(Unit.FromCentimeter(5.2));
        table.AddColumn(Unit.FromCentimeter(2.4));
        table.AddColumn(Unit.FromCentimeter(2.6));
        table.AddColumn(Unit.FromCentimeter(3.0));
        table.AddColumn(Unit.FromCentimeter(2.2));
        table.AddColumn(Unit.FromCentimeter(2.6));

        var head = table.AddRow();
        head.HeadingFormat = true;
        head.Shading.Color = DocColor.FromRgb(245, 247, 250);
        head.TopPadding = Unit.FromPoint(4);
        head.BottomPadding = Unit.FromPoint(4);
        string[] headers =
        [
            localizer is not null ? localizer["Eval360ReportPositionsColRel"].Value : "Pozycja percepcyjna",
            localizer is not null ? localizer["Eval360ReportPositionsColDone"].Value : "Ukończone",
            localizer is not null ? localizer["Eval360ReportPositionsColAvg"].Value : "Średnia ocena",
            localizer is not null ? localizer["Eval360ReportPositionsColStd"].Value : "Oceny standardowe",
            localizer is not null ? localizer["Eval360ReportPositionsColRef"].Value : "Odmowy",
            localizer is not null ? localizer["Eval360ReportPositionsColUnable"].Value : "Brak obserwacji"
        ];
        for (var i = 0; i < headers.Length; i++)
        {
            var p = head.Cells[i].AddParagraph(headers[i]);
            p.Format.Font.Bold = true;
            if (i > 0) p.Format.Alignment = ParagraphAlignment.Center;
        }

        foreach (var rel in report.RelationSummaries)
        {
            var row = table.AddRow();
            row.TopPadding = Unit.FromPoint(3.5);
            row.BottomPadding = Unit.FromPoint(3.5);
            row.Cells[0].AddParagraph(rel.RelationName);
            row.Cells[1].AddParagraph($"{rel.CompletedCount}/{rel.TotalCount}").Format.Alignment = ParagraphAlignment.Center;
            var avgP = row.Cells[2].AddParagraph(FormatScore(rel.AverageScore));
            avgP.Format.Font.Bold = true;
            avgP.Format.Alignment = ParagraphAlignment.Center;
            row.Cells[3].AddParagraph(rel.StandardAnswersCount.ToString()).Format.Alignment = ParagraphAlignment.Center;
            row.Cells[4].AddParagraph(rel.RefusalCount.ToString()).Format.Alignment = ParagraphAlignment.Center;
            row.Cells[5].AddParagraph(rel.UnableToObserveCount.ToString()).Format.Alignment = ParagraphAlignment.Center;
        }

        var subHead = section.AddParagraph(localizer is not null ? localizer["Eval360ReportPositionsChartHeading"].Value : "Wykres średnich dla pozycji percepcyjnych");
        subHead.Format.Font.Bold = true;
        subHead.Format.Font.Size = Unit.FromPoint(10);
        subHead.Format.SpaceBefore = Unit.FromPoint(8);
        subHead.Format.SpaceAfter = Unit.FromPoint(4);
        subHead.Format.KeepWithNext = true;

        var overallSeries = report.RelationSummaries
            .Select((rel, idx) => (rel.RelationName, rel.AverageScore, RelationColor(rel, idx)))
            .ToList();

        AddBarComparisonRow(
            section,
            localizer is not null ? localizer["Eval360ReportPositionsChartTotal"].Value : "Ogółem (pozycje percepcyjne)",
            null,
            overallSeries,
            report.MaxStandardRatingValue,
            highlightSummary: true);

        foreach (var comp in report.Competencies)
        {
            var compSeries = report.RelationSummaries
                .Select((rel, idx) =>
                {
                    var score = comp.ScoresByRelation.TryGetValue(rel.RelationId, out var val) ? val : null;
                    return (rel.RelationName, score, RelationColor(rel, idx));
                })
                .ToList();

            AddBarComparisonRow(
                section,
                comp.Name,
                null,
                compSeries,
                report.MaxStandardRatingValue,
                highlightSummary: false);
        }
    }

    private static void AddCompetenciesAndBehaviorsSection(Section section, Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer)
    {
        section.AddParagraph(
            localizer is not null ? localizer["Eval360ReportCompResultsHeading"].Value : "Wyniki kompetencji i zachowań",
            StyleNames.Heading1);

        var envColLabel = localizer is not null ? localizer["Eval360ReportCompColEnv"].Value : "Otoczenie/Zwierzchnik";
        var selfColLabel = localizer is not null ? localizer["Eval360ReportColSelf"].Value : "Samoocena";

        var summaryTable = section.AddTable();
        summaryTable.Borders.Width = 0.5;
        summaryTable.Borders.Color = DocColor.FromRgb(208, 215, 222);
        summaryTable.AddColumn(Unit.FromCentimeter(11.6));
        summaryTable.AddColumn(Unit.FromCentimeter(3.6));
        summaryTable.AddColumn(Unit.FromCentimeter(2.8));

        var head = summaryTable.AddRow();
        head.HeadingFormat = true;
        head.Shading.Color = DocColor.FromRgb(245, 247, 250);
        head.TopPadding = Unit.FromPoint(4);
        head.BottomPadding = Unit.FromPoint(4);
        head.Cells[0].AddParagraph(localizer is not null ? localizer["Eval360ReportCompColName"].Value : "Kompetencja").Format.Font.Bold = true;
        var envH = head.Cells[1].AddParagraph(envColLabel);
        envH.Format.Font.Bold = true;
        envH.Format.Alignment = ParagraphAlignment.Center;
        var selfH = head.Cells[2].AddParagraph(selfColLabel);
        selfH.Format.Font.Bold = true;
        selfH.Format.Alignment = ParagraphAlignment.Center;

        foreach (var comp in report.Competencies)
        {
            var row = summaryTable.AddRow();
            row.TopPadding = Unit.FromPoint(4);
            row.BottomPadding = Unit.FromPoint(4);
            row.Cells[0].AddParagraph(comp.Name);
            var envP = row.Cells[1].AddParagraph(FormatScore(comp.EnvironmentAverage));
            envP.Format.Font.Bold = true;
            envP.Format.Alignment = ParagraphAlignment.Center;
            var selfP = row.Cells[2].AddParagraph(FormatScore(comp.SelfAssessmentAverage));
            selfP.Format.Font.Bold = true;
            selfP.Format.Alignment = ParagraphAlignment.Center;
        }

        foreach (var comp in report.Competencies)
        {
            var cTitle = section.AddParagraph(localizer is not null
                ? string.Format(localizer["Eval360ReportPdfCompBehaviors"], comp.Name)
                : $"{comp.Name} — zachowania");
            cTitle.Format.Font.Bold = true;
            cTitle.Format.Font.Size = Unit.FromPoint(10);
            cTitle.Format.SpaceBefore = Unit.FromPoint(8);
            cTitle.Format.SpaceAfter = Unit.FromPoint(3);
            cTitle.Format.KeepWithNext = true;

            var bTable = section.AddTable();
            bTable.Borders.Width = 0.5;
            bTable.Borders.Color = DocColor.FromRgb(208, 215, 222);
            bTable.AddColumn(Unit.FromCentimeter(0.9));
            bTable.AddColumn(Unit.FromCentimeter(10.7));
            bTable.AddColumn(Unit.FromCentimeter(3.6));
            bTable.AddColumn(Unit.FromCentimeter(2.8));

            var bHead = bTable.AddRow();
            bHead.HeadingFormat = true;
            bHead.Shading.Color = DocColor.FromRgb(245, 247, 250);
            bHead.TopPadding = Unit.FromPoint(3.5);
            bHead.BottomPadding = Unit.FromPoint(3.5);
            bHead.Cells[0].AddParagraph(localizer is not null ? localizer["Eval360PdfColNo"].Value : "Lp.").Format.Font.Bold = true;
            bHead.Cells[1].AddParagraph(localizer is not null ? localizer["Eval360PdfColBehavior"].Value : "Zachowanie").Format.Font.Bold = true;
            var bEnvH = bHead.Cells[2].AddParagraph(envColLabel);
            bEnvH.Format.Font.Bold = true;
            bEnvH.Format.Alignment = ParagraphAlignment.Center;
            var bSelfH = bHead.Cells[3].AddParagraph(selfColLabel);
            bSelfH.Format.Font.Bold = true;
            bSelfH.Format.Alignment = ParagraphAlignment.Center;

            for (var idx = 0; idx < comp.Behaviors.Count; idx++)
            {
                var behavior = comp.Behaviors[idx];
                var bRow = bTable.AddRow();
                bRow.TopPadding = Unit.FromPoint(3);
                bRow.BottomPadding = Unit.FromPoint(3);
                bRow.Cells[0].AddParagraph((idx + 1).ToString()).Format.Alignment = ParagraphAlignment.Center;
                bRow.Cells[1].AddParagraph(behavior.Description);
                var bEnvP = bRow.Cells[2].AddParagraph(FormatScore(behavior.EnvironmentAverage));
                bEnvP.Format.Font.Bold = true;
                bEnvP.Format.Alignment = ParagraphAlignment.Center;
                var bSelfP = bRow.Cells[3].AddParagraph(FormatScore(behavior.SelfAssessmentAverage));
                bSelfP.Format.Font.Bold = true;
                bSelfP.Format.Alignment = ParagraphAlignment.Center;
            }
        }
    }

    private static void AddQualitativeSection(Section section, Eval360ReportDto report, IStringLocalizer<LocalizationResource>? localizer)
    {
        if (report.QualitativeEntries.Count == 0)
        {
            return;
        }

        var strengths = report.QualitativeEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.StrengthsComment))
            .Select(e => e.StrengthsComment!.Trim())
            .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var development = report.QualitativeEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.DevelopmentAreasComment))
            .Select(e => e.DevelopmentAreasComment!.Trim())
            .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var emptyLabel = localizer is not null ? localizer["Eval360ReportQualitativeEmpty"].Value : "Brak wpisów w tej kategorii.";

        section.AddParagraph(
            localizer is not null ? localizer["Eval360FormQualitativeHeading"].Value : "Ocena jakościowa",
            StyleNames.Heading1);
        AddQualitativeListBox(section, localizer is not null ? localizer["Eval360FormStrengthsLabel"].Value : "Silne strony", strengths, emptyLabel);
        AddQualitativeListBox(section, localizer is not null ? localizer["Eval360FormDevAreasLabel"].Value : "Obszary rozwojowe", development, emptyLabel);
    }

    private static void AddQualitativeListBox(Section section, string title, IReadOnlyList<string> items, string emptyLabel)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.Borders.Color = DocColor.FromRgb(208, 215, 222);
        var col = table.AddColumn(Unit.FromCentimeter(18.0));
        col.LeftPadding = Unit.FromPoint(8);
        col.RightPadding = Unit.FromPoint(8);

        var head = table.AddRow();
        head.Shading.Color = DocColor.FromRgb(245, 247, 250);
        head.TopPadding = Unit.FromPoint(4);
        head.BottomPadding = Unit.FromPoint(4);
        head.Cells[0].AddParagraph(title).Format.Font.Bold = true;

        var body = table.AddRow();
        body.TopPadding = Unit.FromPoint(5);
        body.BottomPadding = Unit.FromPoint(5);
        if (items.Count == 0)
        {
            body.Cells[0].AddParagraph(emptyLabel);
        }
        else
        {
            foreach (var item in items)
            {
                var p = body.Cells[0].AddParagraph($"• {item}");
                p.Format.SpaceAfter = Unit.FromPoint(2.5);
            }
        }

        var spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = Unit.FromPoint(4);
    }

    private static void AddBarComparisonRow(
        Section section,
        string label,
        string? deltaText,
        IReadOnlyList<(string Name, double? Score, DocColor Color)> series,
        int maxValue,
        bool highlightSummary)
    {
        if (series.Count == 0)
        {
            return;
        }

        var borderColor = DocColor.FromRgb(208, 215, 222);
        var bgColor = DocColor.FromRgb(250, 250, 250);
        var trackBg = DocColor.FromRgb(226, 232, 240);
        const int trackSegments = 39;
        const double segmentCm = 0.20; // 39 * 0.20 = 7.80 cm

        var table = section.AddTable();
        table.Borders.Visible = false;
        table.Shading.Color = bgColor;
        table.AddColumn(Unit.FromCentimeter(5.6));
        table.AddColumn(Unit.FromCentimeter(3.1));
        for (var s = 0; s < trackSegments; s++)
        {
            var segCol = table.AddColumn(Unit.FromCentimeter(segmentCm));
            segCol.LeftPadding = Unit.Zero;
            segCol.RightPadding = Unit.Zero;
        }
        table.AddColumn(Unit.FromCentimeter(1.5));

        var scoreColIdx = 2 + trackSegments;
        var totalRows = series.Count + 2; // top spacer + series rows + bottom spacer

        // Top spacer row for clean outer border and uniform spacing above first bar
        var topSpacer = table.AddRow();
        topSpacer.Height = Unit.FromPoint(3);
        topSpacer.HeightRule = RowHeightRule.Exactly;
        topSpacer.TopPadding = Unit.Zero;
        topSpacer.BottomPadding = Unit.Zero;
        topSpacer.Borders.Top.Visible = true;
        topSpacer.Borders.Top.Width = 0.5;
        topSpacer.Borders.Top.Color = borderColor;
        topSpacer.Borders.Left.Visible = true;
        topSpacer.Borders.Left.Width = 0.5;
        topSpacer.Borders.Left.Color = borderColor;
        topSpacer.Borders.Right.Visible = true;
        topSpacer.Borders.Right.Width = 0.5;
        topSpacer.Borders.Right.Color = borderColor;
        topSpacer.Cells[0].MergeDown = totalRows - 1;
        topSpacer.Cells[0].VerticalAlignment = VerticalAlignment.Center;
        var lblPara = topSpacer.Cells[0].AddParagraph(label);
        lblPara.Format.Font.Bold = highlightSummary;
        lblPara.Format.Font.Size = Unit.FromPoint(8.5);
        if (!string.IsNullOrWhiteSpace(deltaText))
        {
            var deltaPara = topSpacer.Cells[0].AddParagraph(deltaText);
            deltaPara.Format.Font.Size = Unit.FromPoint(7.5);
            deltaPara.Format.Font.Color = DocColor.FromRgb(89, 99, 110);
        }

        for (var i = 0; i < series.Count; i++)
        {
            var (name, score, color) = series[i];
            var ratio = score.HasValue && maxValue > 0 ? Math.Clamp(score.Value / maxValue, 0.0, 1.0) : 0.0;
            var filledSegments = (int)Math.Round(trackSegments * ratio);

            var row = table.AddRow();
            row.Height = Unit.FromPoint(14);
            row.HeightRule = RowHeightRule.Exactly;
            row.TopPadding = Unit.FromPoint(3);
            row.BottomPadding = Unit.FromPoint(3);
            row.VerticalAlignment = VerticalAlignment.Center;

            row.Borders.Left.Visible = true;
            row.Borders.Left.Width = 0.5;
            row.Borders.Left.Color = borderColor;
            row.Borders.Right.Visible = true;
            row.Borders.Right.Width = 0.5;
            row.Borders.Right.Color = borderColor;

            var nameP = row.Cells[1].AddParagraph(name);
            nameP.Format.Font.Size = Unit.FromPoint(7.5);
            nameP.Format.Font.Color = DocColor.FromRgb(89, 99, 110);

            if (filledSegments > 0)
            {
                if (filledSegments > 1)
                {
                    row.Cells[2].MergeRight = filledSegments - 1;
                }
                StyleBarCell(row.Cells[2], color, bgColor);
            }

            var remainingSegments = trackSegments - filledSegments;
            if (remainingSegments > 0)
            {
                var remStartIdx = 2 + filledSegments;
                if (remainingSegments > 1)
                {
                    row.Cells[remStartIdx].MergeRight = remainingSegments - 1;
                }
                StyleBarCell(row.Cells[remStartIdx], trackBg, bgColor);
            }

            var valP = row.Cells[scoreColIdx].AddParagraph(FormatScore(score));
            valP.Format.Font.Bold = true;
            valP.Format.Font.Size = Unit.FromPoint(8);
            valP.Format.Alignment = ParagraphAlignment.Right;
        }

        // Bottom spacer row for clean outer border and uniform spacing below last bar
        var bottomSpacer = table.AddRow();
        bottomSpacer.Height = Unit.FromPoint(3);
        bottomSpacer.HeightRule = RowHeightRule.Exactly;
        bottomSpacer.TopPadding = Unit.Zero;
        bottomSpacer.BottomPadding = Unit.Zero;
        bottomSpacer.Borders.Bottom.Visible = true;
        bottomSpacer.Borders.Bottom.Width = 0.5;
        bottomSpacer.Borders.Bottom.Color = borderColor;
        bottomSpacer.Borders.Left.Visible = true;
        bottomSpacer.Borders.Left.Width = 0.5;
        bottomSpacer.Borders.Left.Color = borderColor;
        bottomSpacer.Borders.Right.Visible = true;
        bottomSpacer.Borders.Right.Width = 0.5;
        bottomSpacer.Borders.Right.Color = borderColor;

        table.Rows[0].KeepWith = totalRows - 1;

        var gap = section.AddParagraph();
        gap.Format.SpaceAfter = Unit.FromPoint(3);
    }

    private static void StyleBarCell(Cell cell, DocColor fillColor, DocColor rowBgColor)
    {
        cell.Shading.Color = fillColor;
        cell.AddParagraph().Format.Font.Size = Unit.FromPoint(4);

        cell.Borders.Top.Visible = true;
        cell.Borders.Top.Width = 3;
        cell.Borders.Top.Color = rowBgColor;

        cell.Borders.Bottom.Visible = true;
        cell.Borders.Bottom.Width = 3;
        cell.Borders.Bottom.Color = rowBgColor;
    }

    private static DocColor RelationColor(ReportRelationSummaryDto relation, int index)
    {
        if (relation.IsSelfEsteem)
        {
            return DocColor.FromRgb(14, 112, 14);
        }
        if (relation.IsBoss)
        {
            return DocColor.FromRgb(0, 120, 212);
        }

        DocColor[] palette =
        [
            DocColor.FromRgb(108, 99, 232),
            DocColor.FromRgb(217, 119, 6),
            DocColor.FromRgb(8, 145, 178),
            DocColor.FromRgb(147, 51, 234),
            DocColor.FromRgb(190, 18, 60)
        ];
        return palette[index % palette.Length];
    }

    private static string FormatScore(double? score) =>
        score.HasValue ? score.Value.ToString("0.00", CultureInfo.CurrentCulture) : "—";

    private static string FormatGap(double? envScore, double? selfScore)
    {
        if (!envScore.HasValue || !selfScore.HasValue)
        {
            return "—";
        }
        var diff = Math.Round(envScore.Value - selfScore.Value, 2);
        var sign = diff > 0 ? "+" : string.Empty;
        return $"{sign}{diff.ToString("0.00", CultureInfo.CurrentCulture)}";
    }
}
