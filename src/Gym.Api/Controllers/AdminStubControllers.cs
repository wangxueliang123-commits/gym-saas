using Gym.Api.Auth;
using Gym.Application.Clients;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/audit-logs")]
public sealed class AuditLogsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.SettingsView)]
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? entity,
        [FromQuery] string? action,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListAuditLogsQuery(entity, action, from, to, page, pageSize), cancellationToken));
}

[Route("api/v1/admin/files")]
public sealed class FilesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.SettingsEdit)]
    [HttpPost("upload-token")]
    public async Task<IActionResult> UploadToken([FromBody] CreateUploadTokenCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}
