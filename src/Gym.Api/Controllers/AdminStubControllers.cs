using Gym.Api.Auth;
using Gym.Application.Clients;
using Gym.Shared;
using Microsoft.AspNetCore.Authorization;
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

    [HasPermission(PermissionCodes.SettingsEdit)]
    [HttpPost("{token}/content")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> Upload(string token, CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var type = Request.ContentType;
        if (!string.IsNullOrWhiteSpace(type) && type.Contains(';', StringComparison.Ordinal))
            type = type.Split(';')[0].Trim();
        return OkEnvelope(await Sender.Send(new UploadFileCommand(token, type, buffer.ToArray()), cancellationToken));
    }

    [Authorize]
    [HttpGet("{token}")]
    public async Task<IActionResult> Download(string token, CancellationToken cancellationToken)
    {
        var file = await Sender.Send(new DownloadFileQuery(token), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
