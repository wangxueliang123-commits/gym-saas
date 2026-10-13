using Gym.Api.Auth;
using Gym.Application.Members;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/members")]
public sealed class MembersController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MemberView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] MemberListRequest request, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMembersQuery(request), cancellationToken));

    [HasPermission(PermissionCodes.MemberCreate)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMemberCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.MemberExport)]
    [HttpGet("export")]
    public IActionResult Export() => Todo();

    [HasPermission(PermissionCodes.MemberImport)]
    [HttpPost("import")]
    public IActionResult Import() => Todo();

    [HasPermission(PermissionCodes.MemberView)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetMemberQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateMemberCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.MemberDelete)]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var deleted = await Sender.Send(new DeleteMemberCommand(id), cancellationToken);
        return OkEnvelope(new { id = deleted, deleted = true });
    }

    [HasPermission(PermissionCodes.MemberMerge)]
    [HttpPost("{id:long}/merge")]
    public IActionResult Merge(long id) => Todo();

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpGet("{id:long}/body-tests")]
    public IActionResult ListBodyTests(long id) => Todo();

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPost("{id:long}/body-tests")]
    public IActionResult CreateBodyTest(long id) => Todo();

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPut("{id:long}/tags")]
    public IActionResult SetTags(long id) => Todo();
}
