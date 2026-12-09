#nullable enable

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ebadanie.Features.Eval180.Participants;

[Authorize]
public sealed class ParticipantsTemplateController : ControllerBase
{
    [HttpGet("/eval180/admin/participants/template.xlsx")]
    public IActionResult DownloadTemplate()
    {
        var bytes = ParticipantExcelTemplate.BuildTemplateBytes();
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ParticipantExcelTemplate.FileName);
    }
}

