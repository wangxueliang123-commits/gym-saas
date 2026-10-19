using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Settings;

public record StoreSettingsDto(long Id, string Name, string? Address, string? Phone, string? BusinessHours);

public record UpdateStoreSettingsCommand(string Name, string? Address, string? Phone, string? BusinessHours) : IRequest<StoreSettingsDto>;

public record GetStoreSettingsQuery : IRequest<StoreSettingsDto>;

public record TenantSettingsDto(long Id, string Name, string? ContactPhone, string Plan, DateTime? ExpireAt);

public record UpdateTenantSettingsCommand(string Name, string? ContactPhone) : IRequest<TenantSettingsDto>;

public record GetTenantSettingsQuery : IRequest<TenantSettingsDto>;

public record GetStoreRulesQuery : IRequest<StoreRuleSet>;

public record UpdateStoreRulesCommand(int CancelLeadHours, int CheckinLeadMinutes, bool KeepTimesOnNoShow, int LeaveMaxDays) : IRequest<StoreRuleSet>;

public sealed class UpdateStoreSettingsCommandValidator : AbstractValidator<UpdateStoreSettingsCommand>
{
    public UpdateStoreSettingsCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("门店名称不能为空");
        RuleFor(x => x.Address).MaximumLength(100).WithMessage("地址过长");
        RuleFor(x => x.Phone).MaximumLength(20).WithMessage("电话过长");
        RuleFor(x => x.BusinessHours).MaximumLength(40).WithMessage("营业时间过长");
    }
}

public sealed class UpdateTenantSettingsCommandValidator : AbstractValidator<UpdateTenantSettingsCommand>
{
    public UpdateTenantSettingsCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("租户名称不能为空");
        RuleFor(x => x.ContactPhone).MaximumLength(20).WithMessage("联系电话过长");
    }
}

public sealed class UpdateStoreRulesCommandValidator : AbstractValidator<UpdateStoreRulesCommand>
{
    public UpdateStoreRulesCommandValidator()
    {
        RuleFor(x => x.CancelLeadHours).InclusiveBetween(0, 72).WithMessage("取消提前小时需在 0 到 72 之间");
        RuleFor(x => x.CheckinLeadMinutes).InclusiveBetween(0, 240).WithMessage("签到提前分钟需在 0 到 240 之间");
        RuleFor(x => x.LeaveMaxDays).InclusiveBetween(0, 365).WithMessage("请假天数需在 0 到 365 之间");
    }
}

public sealed class GetStoreSettingsHandler : IRequestHandler<GetStoreSettingsQuery, StoreSettingsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GetStoreSettingsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<StoreSettingsDto> Handle(GetStoreSettingsQuery request, CancellationToken cancellationToken)
    {
        var store = await SettingsMaps.Store(_db, _tenant, cancellationToken);
        return SettingsMaps.StoreDto(store);
    }
}

public sealed class UpdateStoreSettingsHandler : IRequestHandler<UpdateStoreSettingsCommand, StoreSettingsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateStoreSettingsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<StoreSettingsDto> Handle(UpdateStoreSettingsCommand request, CancellationToken cancellationToken)
    {
        var store = await SettingsMaps.Store(_db, _tenant, cancellationToken);
        store.Name = request.Name.Trim();
        store.Address = Blank(request.Address);
        store.Phone = Blank(request.Phone);
        store.BusinessHours = Blank(request.BusinessHours);
        await _db.SaveChangesAsync(cancellationToken);
        return SettingsMaps.StoreDto(store);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class GetTenantSettingsHandler : IRequestHandler<GetTenantSettingsQuery, TenantSettingsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GetTenantSettingsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<TenantSettingsDto> Handle(GetTenantSettingsQuery request, CancellationToken cancellationToken)
    {
        var tenant = await SettingsMaps.Tenant(_db, _tenant, cancellationToken);
        return SettingsMaps.TenantDto(tenant);
    }
}

public sealed class UpdateTenantSettingsHandler : IRequestHandler<UpdateTenantSettingsCommand, TenantSettingsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateTenantSettingsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<TenantSettingsDto> Handle(UpdateTenantSettingsCommand request, CancellationToken cancellationToken)
    {
        var tenant = await SettingsMaps.Tenant(_db, _tenant, cancellationToken);
        tenant.Name = request.Name.Trim();
        tenant.ContactPhone = string.IsNullOrWhiteSpace(request.ContactPhone) ? null : request.ContactPhone.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return SettingsMaps.TenantDto(tenant);
    }
}

public sealed class GetStoreRulesHandler : IRequestHandler<GetStoreRulesQuery, StoreRuleSet>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GetStoreRulesHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<StoreRuleSet> Handle(GetStoreRulesQuery request, CancellationToken cancellationToken)
    {
        var store = await SettingsMaps.Store(_db, _tenant, cancellationToken);
        return StoreRuleSet.Parse(store.Rules);
    }
}

public sealed class UpdateStoreRulesHandler : IRequestHandler<UpdateStoreRulesCommand, StoreRuleSet>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateStoreRulesHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<StoreRuleSet> Handle(UpdateStoreRulesCommand request, CancellationToken cancellationToken)
    {
        var store = await SettingsMaps.Store(_db, _tenant, cancellationToken);
        var rules = new StoreRuleSet(request.CancelLeadHours, request.CheckinLeadMinutes, request.KeepTimesOnNoShow, request.LeaveMaxDays);
        store.Rules = rules.ToJson();
        await _db.SaveChangesAsync(cancellationToken);
        return rules;
    }
}

internal static class SettingsMaps
{
    public static async Task<Domain.Organizations.Store> Store(IGymDbContext db, ITenantContext tenant, CancellationToken cancellationToken) =>
        await db.Stores.FirstOrDefaultAsync(item => item.Id == tenant.StoreId, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "门店不存在");

    public static async Task<Domain.Organizations.Tenant> Tenant(IGymDbContext db, ITenantContext tenant, CancellationToken cancellationToken) =>
        await db.Tenants.FirstOrDefaultAsync(item => item.Id == tenant.TenantId, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "租户不存在");

    public static StoreSettingsDto StoreDto(Domain.Organizations.Store store) =>
        new(store.Id, store.Name, store.Address, store.Phone, store.BusinessHours);

    public static TenantSettingsDto TenantDto(Domain.Organizations.Tenant tenant) =>
        new(tenant.Id, tenant.Name, tenant.ContactPhone, tenant.Plan, tenant.ExpireAt);
}
