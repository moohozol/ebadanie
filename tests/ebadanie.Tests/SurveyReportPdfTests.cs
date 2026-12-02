using System.Text;
using Ebadanie.Features.MindColors;
using PdfSharp.Pdf.IO;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyReportPdfTests
{
    [Theory]
    [InlineData("pl", 'ś')]
    [InlineData("uk", 'і')]
    public async Task CurrentAndRestoredReportsCreatePrivateA4PdfWithUnicodeAndQuestionnaireQr(
        string language,
        char localizedCharacter)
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
        Assert.Equal(current.Scores.Select(score => score.ColorName), restoredWithoutOptionalFields.Scores.Select(score => score.ColorName));
        Assert.Equal(current.Recommendations.Count, restoredWithoutOptionalFields.Recommendations.Count);
        Assert.All(current.Scores, score => Assert.False(string.IsNullOrWhiteSpace(score.Level)));

        VerifyPdf(service.Generate(current));
        VerifyPdf(service.Generate(restored));
    }

    private static void VerifyPdf(byte[] bytes)
    {
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(bytes));
        var pdfText = Encoding.Latin1.GetString(bytes);
        Assert.Contains("/MediaBox", pdfText);
        Assert.Contains("/ToUnicode", pdfText);
        Assert.Contains("/FontFile2", pdfText);
        Assert.Contains(SurveyReportPdfService.PublicQuestionnaireUrl, pdfText);
        Assert.DoesNotContain("private-report-token", pdfText);

        using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
        Assert.NotEmpty(document.Pages);
        Assert.True(document.Pages[0].Height.Point > document.Pages[0].Width.Point);
    }
}
