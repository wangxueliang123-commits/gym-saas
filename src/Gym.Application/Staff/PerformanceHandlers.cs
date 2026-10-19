using System.Globalization;
using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Rules;
using Gym.Domain.Staff;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Staff;

public record CommissionRuleDto(long Id, string Type, decimal? Rate, decimal? Amount, DateTime? EffectiveFrom);

public record CreateCommissionRuleCommand(string Type, decimal? Rate, decimal? Amount, DateTime? EffectiveFrom) : IRequest<CommissionRuleDto>;

public record ListCommissionRulesQuery : IRequest<IReadOnlyList<CommissionRuleDto>>;

public record CommissionDto(long Id, long EmployeeId, string EmployeeName, string? SourceType, long? SourceId, decimal Amount, string Month);

public record ListCommissionsQuery(long? EmployeeId, string? Month) : IRequest<IReadOnlyList<CommissionDto>>;

public record CalculateCommissionsCommand(string Month) : IRequest<CalculateCommissionsResult>;

public record CalculateCommissionsResult(int Count, decimal Total);

public record PayrollDto(long Id, long EmployeeId, string EmployeeName, string Month, decimal Base, decimal CommissionAmount, decimal Deduction, decimal Total, string Status);

public record ListPayrollsQuery(string? Month) : IRequest<IReadOnlyList<PayrollDto>>;

public record GeneratePayrollCommand(string Month) : IRequest<IReadOnlyList<PayrollDto>>;

public sealed class CreateCommissionRuleCommandValidator : AbstractValidator<CreateCommissionRuleCommand>
{
    public CreateCommissionRuleCommandValidator()
    {
        RuleFor(x => x.Type).Must(type => CommissionTypes.All.Contains(type)).WithMessage("提成类型无效");
        RuleFor(x => x.Rate).Must(rate => rate is >= 0 and <= 100).When(x => x.Type == CommissionTypes.CardRate).WithMessage("售卡提成比例需在 0 到 100 之间");
        RuleFor(x => x.Amount).Must(amount => amount is >= 0).When(x => x.Type == CommissionTypes.LessonAmount).WithMessage("课时提成不能为负");
    }
}

public sealed class CalculateCommissionsCommandValidator : AbstractValidator<CalculateCommissionsCommand>
{
    public CalculateCommissionsCommandValidator() =>
        RuleFor(x => x.Month).Must(PerformanceClock.ValidMonth).WithMessage("月份格式应为 yyyy-MM");
}

public sealed class GeneratePayrollCommandValidator : AbstractValidator<GeneratePayrollCommand>
{
    public GeneratePayrollCommandValidator() =>
        RuleFor(x => x.Month).Must(PerformanceClock.ValidMonth).WithMessage("月份格式应为 yyyy-MM");
}

public sealed class ListCommissionRulesHandler : IRequestHandler<ListCommissionRulesQuery, IReadOnlyList<CommissionRuleDto>>
{
    private readonly IGymDbContext _db;
    public ListCommissionRulesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CommissionRuleDto>> Handle(ListCommissionRulesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.CommissionRules.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(PerformanceMaps.Rule).ToList();
    }
}

public sealed class CreateCommissionRuleHandler : IRequestHandler<CreateCommissionRuleCommand, CommissionRuleDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateCommissionRuleHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CommissionRuleDto> Handle(CreateCommissionRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = new CommissionRule
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Type = request.Type,
            Rule = request.Type == CommissionTypes.CardRate
                ? JsonSerializer.Serialize(new { rate = request.Rate }, JsonDefaults.Options)
                : JsonSerializer.Serialize(new { amount = request.Amount }, JsonDefaults.Options),
            EffectiveFrom = request.EffectiveFrom,
            CreatedBy = _tenant.UserId
        };
        _db.CommissionRules.Add(rule);
        await _db.SaveChangesAsync(cancellationToken);
        return PerformanceMaps.Rule(rule);
    }
}

public sealed class ListCommissionsHandler : IRequestHandler<ListCommissionsQuery, IReadOnlyList<CommissionDto>>
{
    private readonly IGymDbContext _db;
    public ListCommissionsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CommissionDto>> Handle(ListCommissionsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.Commissions.AsNoTracking().AsQueryable();
        if (request.EmployeeId is > 0)
            query = query.Where(item => item.EmployeeId == request.EmployeeId);
        if (!string.IsNullOrWhiteSpace(request.Month))
            query = query.Where(item => item.Month == request.Month);
        var rows = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        var names = await PerformanceMaps.EmployeeNames(_db, rows.Select(item => item.EmployeeId), cancellationToken);
        return rows.Select(item => new CommissionDto(item.Id, item.EmployeeId, names.GetValueOrDefault(item.EmployeeId, ""), item.SourceType, item.SourceId, item.Amount, item.Month)).ToList();
    }
}

public sealed class CalculateCommissionsHandler : IRequestHandler<CalculateCommissionsCommand, CalculateCommissionsResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CalculateCommissionsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CalculateCommissionsResult> Handle(CalculateCommissionsCommand request, CancellationToken cancellationToken)
    {
        if (await _db.Payrolls.AnyAsync(item => item.Month == request.Month, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "该月工资单已生成");

        PerformanceClock.TryMonth(request.Month, out var start, out var end);
        var employees = await _db.Employees.ToListAsync(cancellationToken);
        var rules = (await _db.CommissionRules.AsNoTracking().ToListAsync(cancellationToken))
            .Where(rule => PerformanceMaps.Applies(rule, end))
            .ToList();
        var orders = await _db.Orders.AsNoTracking()
            .Where(item => item.OrderType == "card" && item.Status == Statuses.Paid && item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => new { item.Id, item.CreatedBy, item.PaidAmount })
            .ToListAsync(cancellationToken);
        var lessons = await _db.PtLessons.AsNoTracking()
            .Where(item => item.Status == ClassRules.Completed && item.StartAt >= start && item.StartAt < end)
            .Select(item => new { item.Id, item.CoachId })
            .ToListAsync(cancellationToken);

        var existing = await _db.Commissions.Where(item => item.Month == request.Month).ToListAsync(cancellationToken);
        foreach (var row in existing)
            _db.Commissions.Remove(row);

        var created = new List<Commission>();
        foreach (var employee in employees)
        {
            foreach (var rule in rules.Where(item => item.Type == CommissionTypes.CardRate))
            {
                var rate = PerformanceMaps.Number(rule, "rate");
                foreach (var order in orders.Where(item => item.CreatedBy == employee.UserId))
                {
                    var amount = FinanceRules.Round(order.PaidAmount * rate / 100m);
                    if (amount <= 0)
                        continue;
                    created.Add(NewCommission(employee.Id, "card", order.Id, amount, request.Month));
                }
            }

            foreach (var rule in rules.Where(item => item.Type == CommissionTypes.LessonAmount))
            {
                var amount = FinanceRules.Round(PerformanceMaps.Number(rule, "amount"));
                if (amount <= 0)
                    continue;
                foreach (var lesson in lessons.Where(item => item.CoachId == employee.UserId))
                    created.Add(NewCommission(employee.Id, "pt", lesson.Id, amount, request.Month));
            }
        }

        _db.Commissions.AddRange(created);
        await _db.SaveChangesAsync(cancellationToken);
        return new CalculateCommissionsResult(created.Count, FinanceRules.Round(created.Sum(item => item.Amount)));
    }

    private Commission NewCommission(long employeeId, string sourceType, long sourceId, decimal amount, string month) => new()
    {
        TenantId = _tenant.TenantId,
        StoreId = _tenant.StoreId,
        EmployeeId = employeeId,
        SourceType = sourceType,
        SourceId = sourceId,
        Amount = amount,
        Month = month,
        CreatedBy = _tenant.UserId
    };
}

public sealed class ListPayrollsHandler : IRequestHandler<ListPayrollsQuery, IReadOnlyList<PayrollDto>>
{
    private readonly IGymDbContext _db;
    public ListPayrollsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PayrollDto>> Handle(ListPayrollsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.Payrolls.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Month))
            query = query.Where(item => item.Month == request.Month);
        var rows = await query.OrderByDescending(item => item.Month).ToListAsync(cancellationToken);
        var names = await PerformanceMaps.EmployeeNames(_db, rows.Select(item => item.EmployeeId), cancellationToken);
        return rows.Select(item => PerformanceMaps.Payroll(item, names.GetValueOrDefault(item.EmployeeId, ""))).ToList();
    }
}

public sealed class GeneratePayrollHandler : IRequestHandler<GeneratePayrollCommand, IReadOnlyList<PayrollDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GeneratePayrollHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<PayrollDto>> Handle(GeneratePayrollCommand request, CancellationToken cancellationToken)
    {
        if (await _db.Payrolls.AnyAsync(item => item.Month == request.Month, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "该月工资单已生成");

        var employees = await _db.Employees.ToListAsync(cancellationToken);
        var commissions = await _db.Commissions.AsNoTracking().Where(item => item.Month == request.Month).ToListAsync(cancellationToken);
        var names = await PerformanceMaps.EmployeeNames(_db, employees.Select(item => item.Id), cancellationToken);
        var rows = new List<Payroll>();
        foreach (var employee in employees)
        {
            var commission = FinanceRules.Round(commissions.Where(item => item.EmployeeId == employee.Id).Sum(item => item.Amount));
            rows.Add(new Payroll
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                EmployeeId = employee.Id,
                Month = request.Month,
                Base = employee.BaseSalary,
                CommissionAmount = commission,
                Deduction = 0,
                Total = FinanceRules.Round(employee.BaseSalary + commission),
                Status = "draft",
                CreatedBy = _tenant.UserId
            });
        }

        _db.Payrolls.AddRange(rows);
        await _db.SaveChangesAsync(cancellationToken);
        return rows.Select(item => PerformanceMaps.Payroll(item, names.GetValueOrDefault(item.EmployeeId, ""))).ToList();
    }
}

internal static class PerformanceClock
{
    public static bool ValidMonth(string? month) => TryMonth(month, out _, out _);

    public static bool TryMonth(string? month, out DateTime start, out DateTime end)
    {
        start = default;
        end = default;
        if (string.IsNullOrWhiteSpace(month) || !DateTime.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return false;
        start = AppClock.ChinaToUtc(DateTime.SpecifyKind(day, DateTimeKind.Unspecified));
        end = AppClock.ChinaToUtc(DateTime.SpecifyKind(day.AddMonths(1), DateTimeKind.Unspecified));
        return true;
    }
}

internal static class PerformanceMaps
{
    public static CommissionRuleDto Rule(CommissionRule rule)
    {
        decimal? rate = rule.Type == CommissionTypes.CardRate ? Number(rule, "rate") : null;
        decimal? amount = rule.Type == CommissionTypes.LessonAmount ? Number(rule, "amount") : null;
        return new CommissionRuleDto(rule.Id, rule.Type, rate, amount, rule.EffectiveFrom);
    }

    public static decimal Number(CommissionRule rule, string name)
    {
        if (string.IsNullOrWhiteSpace(rule.Rule))
            return 0;
        using var document = JsonDocument.Parse(rule.Rule);
        return document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDecimal()
            : 0;
    }

    public static bool Applies(CommissionRule rule, DateTime monthEndUtc)
    {
        if (rule.EffectiveFrom is null)
            return true;
        var from = rule.EffectiveFrom.Value;
        var fromUtc = from.Kind == DateTimeKind.Utc
            ? from
            : AppClock.ChinaToUtc(DateTime.SpecifyKind(from, DateTimeKind.Unspecified));
        return fromUtc < monthEndUtc;
    }

    public static PayrollDto Payroll(Payroll row, string name) =>
        new(row.Id, row.EmployeeId, name, row.Month, row.Base, row.CommissionAmount, row.Deduction, row.Total, row.Status);

    public static async Task<Dictionary<long, string>> EmployeeNames(IGymDbContext db, IEnumerable<long> employeeIds, CancellationToken cancellationToken)
    {
        var ids = employeeIds.Distinct().ToList();
        var employees = await db.Employees.AsNoTracking().Where(item => ids.Contains(item.Id)).Select(item => new { item.Id, item.UserId }).ToListAsync(cancellationToken);
        var userIds = employees.Select(item => item.UserId).ToList();
        var users = await db.Users.AsNoTracking().Where(item => userIds.Contains(item.Id)).ToListAsync(cancellationToken);
        return employees.ToDictionary(
            item => item.Id,
            item =>
            {
                var user = users.FirstOrDefault(row => row.Id == item.UserId);
                return user?.DisplayName ?? user?.UserName ?? "";
            });
    }
}
