using Gym.Api.Auth;
using Gym.Application.Auth;
using Gym.Application.Clients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gym.Api.Controllers;

[ApiExplorerSettings(GroupName = "admin")]
[Route("api/v1/auth")]
public sealed class AuthController : ApiControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("sms-code")]
    public async Task<IActionResult> SmsCode([FromBody] SendStaffSmsCodeCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("sms-login")]
    public async Task<IActionResult> SmsLogin([FromBody] StaffSmsLoginCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutCommand command, CancellationToken cancellationToken)
    {
        await Sender.Send(command, cancellationToken);
        return OkEnvelope(new { loggedOut = true });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetCurrentUserQuery(), cancellationToken));
}

[ApiExplorerSettings(GroupName = "member")]
[AllowAnonymous]
[Route("api/v1/member/auth")]
public sealed class MemberAuthController : ApiControllerBase
{
    [EnableRateLimiting("auth")]
    [HttpPost("wx-login")]
    public async Task<IActionResult> WxLogin([FromBody] MemberWxLoginCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [EnableRateLimiting("auth")]
    [HttpPost("phone-login")]
    public async Task<IActionResult> PhoneLogin([FromBody] MemberPhoneLoginCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [Authorize]
    [HttpPost("bind-phone")]
    public async Task<IActionResult> BindPhone([FromBody] BindMemberPhoneCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}
