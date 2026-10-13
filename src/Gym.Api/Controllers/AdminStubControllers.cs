using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/audit-logs")]
public sealed class AuditLogsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
}

[Route("api/v1/admin/files")]
public sealed class FilesController : AdminControllerBase
{
    [HttpPost("upload-token")] public IActionResult UploadToken() => Todo();
}
