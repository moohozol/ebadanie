#nullable enable

namespace Ebadanie.Features.MindColors;

public sealed class SurveyFlowState
{
    private string? _cultureName;
    private MindColorsPageContent? _pageContent;
    private SurveySession? _session;

    public SurveyReportSnapshot? SavedReport { get; private set; }
    public string? ReportAccessCode { get; private set; }
    public bool HasStarted => _pageContent is not null;

    public SurveyDefinition Definition =>
        PageContent.Definition;

    public MindColorsPageContent PageContent =>
        _pageContent ?? throw new InvalidOperationException("The survey has not been started.");

    public SurveySession Session =>
        _session ?? throw new InvalidOperationException("The survey has not been started.");

    public SurveyResult? Result
    {
        get
        {
            var definition = _pageContent?.Definition;
            var session = _session;
            if (definition is null || session is null ||
                definition.Rows.Any(row => !session.GetAnswer(row.Id).IsConfirmed))
            {
                return null;
            }

            return session.CalculateResult();
        }
    }

    public void StartOrResume(string cultureName, MindColorsPageContent pageContent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);
        ArgumentNullException.ThrowIfNull(pageContent);

        if (_session is not null && StringComparer.OrdinalIgnoreCase.Equals(_cultureName, cultureName))
        {
            return;
        }

        _cultureName = cultureName;
        _pageContent = pageContent;
        _session = new SurveySession(pageContent.Definition);
        SavedReport = null;
        ReportAccessCode = null;
    }

    public void SetSavedReport(SurveyReportSnapshot report, string accessCode)
    {
        SavedReport = report;
        ReportAccessCode = accessCode;
    }

    public void ForgetSavedReport()
    {
        SavedReport = null;
        ReportAccessCode = null;
    }

    public void Restart()
    {
        _session = new SurveySession(Definition);
        ForgetSavedReport();
    }
}
