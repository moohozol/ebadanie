using System.Text;
using Ebadanie.Features.MindColors;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using PdfSharp.Pdf.IO;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyReportPdfTests
{
    [Theory]
    [InlineData("pl", 'ł', "Kolory umysłu")]
    [InlineData("en", 'M', "Mind Colors")]
    [InlineData("uk", 'і', "Кольори розуму")]
    public async Task CurrentAndRestoredReportsCreatePrivateA4PdfWithUnicodeAndQuestionnaireQr(
        string language,
        char localizedCharacter,
        string expectedTitle)
    {
        var content = await MindColorsTestContent.Provider.LoadAsync(language);
        var flow = new SurveyFlowState();
        flow.StartOrResume(language, content);
        foreach (var row in content.Definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var service = new SurveyReportPdfService();
        var current = SurveyReportPdfModelFactory.FromCurrent(flow);
        var snapshot = SurveyReportSnapshot.Create(flow);
        var restored = SurveyReportPdfModelFactory.FromSnapshot(snapshot, content);
        var legacySnapshot = snapshot with
        {
            ColorNames = new Dictionary<SurveyColor, string>(),
            Levels = new Dictionary<SurveyColor, SurveyScoreLevel>(),
            Recommendations = []
        };
        var restoredWithoutOptionalFields = SurveyReportPdfModelFactory.FromSnapshot(legacySnapshot, content);

        Assert.Contains(localizedCharacter, current.Title);
        Assert.Contains(expectedTitle, current.Title);
        Assert.Equal(current.Scores.Select(score => score.ColorName), restoredWithoutOptionalFields.Scores.Select(score => score.ColorName));
        Assert.Equal(current.Recommendations.Count, restoredWithoutOptionalFields.Recommendations.Count);
        Assert.All(current.Scores, score => Assert.False(string.IsNullOrWhiteSpace(score.Level)));
        if (language == "pl")
        {
            Assert.NotNull(current.Reflection);
            Assert.NotNull(current.Recommendations[0].ReflectionPrompts);
        }
        else
        {
            Assert.Null(current.Reflection);
            Assert.All(current.Recommendations, recommendation =>
                Assert.Null(recommendation.ReflectionPrompts));
        }

        VerifyPdf(service.Generate(current), language != "en");
        VerifyPdf(service.Generate(restored), language != "en");
    }

    [Fact]
    public void LongDescriptionsCanSpanMultiplePages()
    {
        var trait = new SurveyRecommendationTrait("Cecha", string.Join(" ", Enumerable.Repeat("Długi opis z polskimi znakami.", 1200)));
        var report = new SurveyReportPdfModel(
            "pl", "Kolory umysłu", "Wprowadzenie", "Wyniki", "Podsumowanie",
            "punkty", "procent", "Wykres", "Rekomendacje", "Opisy", "Sprawdź",
            [new(SurveyColor.Red, "Czerwony", 10, 50, "Poziom")],
            [new(SurveyColor.Red, "Czerwony", "Cechy", [trait])]);

        var bytes = new SurveyReportPdfService().Generate(report);
        VerifyPdf(bytes, true);
        using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
        Assert.True(document.Pages.Count > 2);
    }

    [Fact]
    public void LongHeroAndTraitTextCanFlowAcrossPages()
    {
        var longText = string.Join(" ", Enumerable.Repeat("Wielowierszowy tekst z polskimi znakami.", 600));
        var report = new SurveyReportPdfModel(
            "pl", "Kolory umysłu", longText, "Wyniki", "Podsumowanie",
            "punkty", "procent", "Wykres", "Rekomendacje", "Opisy", "Sprawdź",
            [new(SurveyColor.Blue, "Niebieski", 10, 50, "Poziom")],
            [new(SurveyColor.Blue, "Niebieski", "Cechy", [new(longText, "Opis")])]);

        var bytes = new SurveyReportPdfService().Generate(report);
        VerifyPdf(bytes, true);
        using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
        Assert.True(document.Pages.Count > 2);
    }

    [Fact]
    public void ReflectionPrecedesAnUnsplitFinalCallToAction()
    {
        var report = new SurveyReportPdfModel(
            "pl", "Kolory umysłu", "Wprowadzenie", "Wyniki", "Podsumowanie",
            "punkty", "procent", "Wykres", "Rekomendacje", "Opisy", "Otwórz kwestionariusz",
            [new(SurveyColor.Red, "Czerwony", 10, 50, "Poziom")],
            [],
            new("Jak korzystać z tego raportu", ["Pierwsza refleksja.", "Druga refleksja."]));
        var section = new Document().AddSection();

        SurveyReportPdfService.AddFinalBlocks(section, report);

        var finalBlock = Assert.IsType<Table>(section.Elements[section.Elements.Count - 1]);
        Assert.True(finalBlock.KeepTogether);
        Assert.IsType<Paragraph>(section.Elements[section.Elements.Count - 2]);
    }

    [Fact]
    public void ReflectionPromptTilesHaveVisibleSeparators()
    {
        var recommendation = new SurveyReportPdfRecommendation(
            SurveyColor.Red,
            "Czerwony",
            "Cechy",
            [],
            "Tematy do autorefleksji",
            ["działanie", "cel", "tempo", "niezależność", "granice", "ryzyko"]);
        var section = new Document().AddSection();

        SurveyReportPdfService.AddReflectionPrompts(section, recommendation);

        var table = Assert.IsType<Table>(section.Elements[section.Elements.Count - 1]);
        Assert.True(table.Borders.Visible);
        Assert.True(table.Borders.Width.Point >= 4);
    }

    private static void VerifyPdf(byte[] bytes, bool expectUnicode)
    {
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(bytes));
        var pdfText = Encoding.Latin1.GetString(bytes);
        Assert.Contains("/MediaBox", pdfText);
        if (expectUnicode)
        {
            Assert.Contains("/ToUnicode", pdfText);
        }
        Assert.Contains("/FontFile2", pdfText);
        Assert.Contains("/Subtype/Image", pdfText);
        Assert.Contains(SurveyReportPdfService.PublicQuestionnaireUrl, pdfText);
        Assert.DoesNotContain("private-report-token", pdfText);

        using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
        Assert.NotEmpty(document.Pages);
        Assert.True(document.Pages[0].Height.Point > document.Pages[0].Width.Point);
    }
}
