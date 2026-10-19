using Gym.Api.Auth;
using Gym.Api.Http;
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
    public async Task<IActionResult> Export([FromQuery] MemberListRequest request, CancellationToken cancellationToken)
    {
        var rows = await Sender.Send(new ExportMembersQuery(request), cancellationToken);
        var headers = new[] { "Id", "姓名", "手机号", "性别", "状态", "来源", "紧急联系人", "备注", "创建时间" };
        var body = rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.Id, row.Name, row.Phone, row.Gender.ToString(), row.Status, row.Source ?? "",
            row.EmergencyContact ?? "", row.Remark ?? "", row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
        }).ToList();
        var bytes = TabularFile.WriteXlsx(headers, body);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "members.xlsx");
    }

    [HasPermission(PermissionCodes.MemberImport)]
    [HttpPost("import")]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Import(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(ApiResponse<object>.Fail(ErrorCodes.ValidationFailed, "请上传文件", TraceId));
        await using var stream = file.OpenReadStream();
        IReadOnlyList<Dictionary<string, string>> table;
        try
        {
            table = TabularFile.Read(stream, file.FileName);
        }
        catch (Exception)
        {
            return BadRequest(ApiResponse<object>.Fail(ErrorCodes.ValidationFailed, "无法读取 Excel 或 CSV", TraceId));
        }

        var rows = table.Select(row => new ImportMemberRow(
            Value(row, "姓名", "name"),
            Value(row, "手机号", "phone"),
            ParseGender(Value(row, "性别", "gender")),
            ParseDate(Value(row, "生日", "birthday")),
            NullIfEmpty(Value(row, "来源", "source")),
            NullIfEmpty(Value(row, "紧急联系人", "emergencyContact")),
            NullIfEmpty(Value(row, "备注", "remark")))).ToList();
        return OkEnvelope(await Sender.Send(new ImportMembersCommand(rows), cancellationToken));
    }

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
    public async Task<IActionResult> Merge(long id, [FromBody] MergeMembersCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpGet("{id:long}/body-tests")]
    public async Task<IActionResult> ListBodyTests(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListBodyTestsQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPost("{id:long}/body-tests")]
    public async Task<IActionResult> CreateBodyTest(long id, [FromBody] CreateBodyTestCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { MemberId = id }, cancellationToken));

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPut("{id:long}/tags")]
    public async Task<IActionResult> SetTags(long id, [FromBody] SetMemberTagsCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    private static string Value(Dictionary<string, string> row, params string[] names)
    {
        foreach (var name in names)
        {
            if (row.TryGetValue(name, out var value))
                return value;
        }

        return "";
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int ParseGender(string value) => value.Trim() switch
    {
        "1" or "男" => 1,
        "2" or "女" => 2,
        _ => 0
    };

    private static DateTime? ParseDate(string value) =>
        DateTime.TryParse(value, out var date) ? date : null;
}

[Route("api/v1/admin/member-tags")]
public sealed class MemberTagsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MemberView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberTagsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.MemberEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMemberTagCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}
