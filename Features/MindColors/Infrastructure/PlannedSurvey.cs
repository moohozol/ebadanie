#nullable enable

namespace Ebadanie.Features.MindColors;

public sealed class PlannedSurvey
{
    public Guid Id { get; set; }
    public string AdministratorId { get; set; } = "";
    public string AdministratorName { get; set; } = "";
    public string Project { get; set; } = "";
    public string Email { get; set; } = "";
    public long CreatedTicks { get; set; }
    public string? TokenHash { get; set; }
    public string? ProtectedToken { get; set; }
    public long? TokenExpiresTicks { get; set; }
    public long? CompletedTicks { get; set; }
    public Guid? ReportId { get; set; }
}
