#nullable enable

namespace MindColors.Features.MindColors;

public sealed class SurveyFlowState
{
    private string? _cultureName;
    private SurveyDefinition? _definition;
    private SurveySession? _session;

    public SurveyReportSnapshot? SavedReport { get; private set; }
    public string? ReportAccessCode { get; private set; }
    public bool HasStarted => _definition is not null;

    public SurveyDefinition Definition =>
        _definition ?? throw new InvalidOperationException("The survey has not been started.");

    public SurveySession Session =>
        _session ?? throw new InvalidOperationException("The survey has not been started.");

    public SurveyResult? Result
    {
        get
        {
            var definition = _definition;
            var session = _session;
            if (definition is null || session is null ||
                definition.Rows.Any(row => !session.GetAnswer(row.Id).IsConfirmed))
            {
                return null;
            }

            return session.CalculateResult();
        }
    }

    public void StartOrResume(string cultureName, SurveyDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);
        ArgumentNullException.ThrowIfNull(definition);

        if (_session is not null && StringComparer.OrdinalIgnoreCase.Equals(_cultureName, cultureName))
        {
            return;
        }

        _cultureName = cultureName;
        _definition = definition;
        _session = new SurveySession(definition);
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
