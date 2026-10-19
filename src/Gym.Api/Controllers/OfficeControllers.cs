using Gym.Api.Auth;
using Gym.Api.Http;
using Gym.Application.Contracts;
using Gym.Application.Reports;
using Gym.Application.Settings;
using Gym.Application.Staff;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/employees")]
public sealed class EmployeesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.StaffView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListEmployeesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.StaffEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateEmployeeCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.StaffEdit)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateEmployeeBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new UpdateEmployeeCommand(id, body.DisplayName, body.Position, body.HireDate, body.BaseSalary, body.RoleId, body.Status), cancellationToken));
}

[Route("api/v1/admin/permissions")]
public sealed class PermissionsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.RoleView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListPermissionPointsQuery(), cancellationToken));
}

[Route("api/v1/admin/roles")]
public sealed class RolesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.RoleView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListRolesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.RoleEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRoleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.RoleEdit)]
    [HttpPut("{id:long}/permissions")]
    public async Task<IActionResult> Permissions(long id, [FromBody] RolePermissionBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ReplaceRolePermissionsCommand(id, body.PermissionCodes), cancellationToken));
}

[Route("api/v1/admin/commission-rules")]
public sealed class CommissionRulesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CommissionView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCommissionRulesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.CommissionEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCommissionRuleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/commissions")]
public sealed class CommissionsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CommissionView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? employeeId, [FromQuery] string? month, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCommissionsQuery(employeeId, month), cancellationToken));

    [HasPermission(PermissionCodes.CommissionEdit)]
    [HttpPost("calculate")]
    public async Task<IActionResult> Calculate([FromBody] CalculateCommissionsCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/payrolls")]
public sealed class PayrollsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CommissionView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? month, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListPayrollsQuery(month), cancellationToken));

    [HasPermission(PermissionCodes.CommissionEdit)]
    [HttpPost("generate")]
    public async Task<IActionResult> Generate([FromBody] GeneratePayrollCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/contract-templates")]
public sealed class ContractTemplatesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ContractView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListContractTemplatesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ContractEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateContractTemplateCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/contracts")]
public sealed class ContractsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ContractView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListContractsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ContractEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateContractCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.ContractView)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetContractQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.ContractEdit)]
    [HttpPost("{id:long}/sign")]
    public async Task<IActionResult> Sign(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new SignContractCommand(id), cancellationToken));
}

[Route("api/v1/admin/reports")]
public sealed class ReportsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DashboardQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("members")]
    public async Task<IActionResult> Members([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new MemberReportQuery(from, to), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("cards")]
    public async Task<IActionResult> Cards(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CardReportQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("checkins")]
    public async Task<IActionResult> Checkins([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CheckinReportQuery(from, to), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("classes")]
    public async Task<IActionResult> Classes([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ClassReportQuery(from, to), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("sales")]
    [HttpGet("revenue")]
    public async Task<IActionResult> Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? groupBy, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new RevenueReportQuery(from, to, groupBy), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("stores")]
    public async Task<IActionResult> Stores([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new StoreReportQuery(from, to), cancellationToken));

    [HasPermission(PermissionCodes.ReportView)]
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string kind, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken)
    {
        var table = await Sender.Send(new ExportReportQuery(kind, from, to), cancellationToken);
        var bytes = TabularFile.WriteXlsx(table.Headers, table.Rows);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", table.FileName);
    }
}

[Route("api/v1/admin/settings")]
public sealed class SettingsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.SettingsView)]
    [HttpGet("store")]
    public async Task<IActionResult> GetStore(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetStoreSettingsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.SettingsEdit)]
    [HttpPut("store")]
    public async Task<IActionResult> UpdateStore([FromBody] UpdateStoreSettingsCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.SettingsView)]
    [HttpGet("tenant")]
    public async Task<IActionResult> GetTenant(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetTenantSettingsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.SettingsEdit)]
    [HttpPut("tenant")]
    public async Task<IActionResult> UpdateTenant([FromBody] UpdateTenantSettingsCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.SettingsView)]
    [HttpGet("rules")]
    public async Task<IActionResult> GetRules(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetStoreRulesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.SettingsEdit)]
    [HttpPut("rules")]
    public async Task<IActionResult> UpdateRules([FromBody] UpdateStoreRulesCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

public sealed record UpdateEmployeeBody(string DisplayName, string? Position, DateTime? HireDate, decimal BaseSalary, long RoleId, string Status);

public sealed record RolePermissionBody(List<string> PermissionCodes);
