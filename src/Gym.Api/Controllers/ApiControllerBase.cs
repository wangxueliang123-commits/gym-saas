using Gym.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ISender Sender => HttpContext.RequestServices.GetRequiredService<ISender>();

    protected string TraceId => HttpContext.TraceIdentifier;

    protected IActionResult OkEnvelope<T>(T? data) =>
        Ok(ApiResponse<T>.Success(data, TraceId));

    protected IActionResult Todo() =>
        StatusCode(StatusCodes.Status501NotImplemented, ApiResponse<object>.Fail(ErrorCodes.NotImplemented, "TODO", TraceId));
}

[ApiExplorerSettings(GroupName = "admin")]
[Microsoft.AspNetCore.Authorization.Authorize]
public abstract class AdminControllerBase : ApiControllerBase;

[ApiExplorerSettings(GroupName = "member")]
[Microsoft.AspNetCore.Authorization.Authorize]
public abstract class MemberAppControllerBase : ApiControllerBase;

[ApiExplorerSettings(GroupName = "coach")]
[Microsoft.AspNetCore.Authorization.Authorize]
public abstract class CoachControllerBase : ApiControllerBase;

[ApiExplorerSettings(GroupName = "platform")]
[Authorize(Roles = RoleCodes.Platform)]
public abstract class PlatformControllerBase : ApiControllerBase;

[ApiExplorerSettings(GroupName = "device")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
public abstract class DeviceControllerBase : ApiControllerBase;
