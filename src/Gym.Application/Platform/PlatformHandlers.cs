using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Operations;
using Gym.Domain.Organizations;
using Gym.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Platform;

public record TenantAdminDto(long Id, string Code, string Name, string Plan, DateTime? ExpireAt, string Status, string? ContactPhone, int MaxStores, DateTime CreatedAt);

public record PlanDto(long Id, string Code, string Name, decimal PriceYear, int MaxStores, string? Features, string Status);

public record AnnouncementDto(long Id, string Title, string Content, string Status, DateTime? PublishAt, DateTime? ExpireAt, DateTime CreatedAt);

public record TicketDto(long Id, long TenantId, long StoreId, string Title, string Content, string? Contact, string Status, string? Reply, DateTime CreatedAt);

public record ListPlatformTenantsQuery : IRequest<IReadOnlyList<TenantAdminDto>>;

public record CreatePlatformTenantCommand(
    string Code,
    string Name,
    string Plan,
    DateTime? ExpireAt,
    int MaxStores,
    string? ContactPhone,
    string? AdminUserName,
    string? AdminPassword,
    string? AdminDisplayName) : IRequest<TenantAdminDto>;

public record UpdatePlatformTenantCommand(long Id, string Name, string Plan, DateTime? ExpireAt, int MaxStores, string? ContactPhone) : IRequest<TenantAdminDto>;

public record ChangePlatformTenantStatusCommand(long Id, string Status) : IRequest<TenantAdminDto>;

public record ListPlansQuery : IRequest<IReadOnlyList<PlanDto>>;

public record CreatePlanCommand(string Code, string Name, decimal PriceYear, int MaxStores, string? Features) : IRequest<PlanDto>;

public record ListAnnouncementsQuery : IRequest<IReadOnlyList<AnnouncementDto>>;

public record CreateAnnouncementCommand(string Title, string Content, DateTime? PublishAt, DateTime? ExpireAt) : IRequest<AnnouncementDto>;

public record ListPlatformTicketsQuery(string? Status) : IRequest<IReadOnlyList<TicketDto>>;

public record UpdatePlatformTicketCommand(long Id, string Status, string? Reply) : IRequest<TicketDto>;

public record CreateSupportTicketCommand(string Title, string Content, string? Contact) : IRequest<TicketDto>;

public record ListSupportTicketsQuery : IRequest<IReadOnlyList<TicketDto>>;

public sealed class CreatePlatformTenantCommandValidator : AbstractValidator<CreatePlatformTenantCommand>
{
    public CreatePlatformTenantCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches("^[a-z0-9]{3,20}$").WithMessage("租户编码需为 3 到 20 位小写字母或数字");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Plan).NotEmpty().MaximumLength(20);
        RuleFor(x => x.MaxStores).InclusiveBetween(1, 500);
        RuleFor(x => x.ContactPhone).MaximumLength(30);
        RuleFor(x => x.AdminPassword).NotEmpty().MinimumLength(8).When(x => !string.IsNullOrWhiteSpace(x.AdminUserName)).WithMessage("初始管理员密码至少 8 位");
        RuleFor(x => x.AdminUserName).MaximumLength(40);
    }
}

public sealed class UpdatePlatformTenantCommandValidator : AbstractValidator<UpdatePlatformTenantCommand>
{
    public UpdatePlatformTenantCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Plan).NotEmpty().MaximumLength(20);
        RuleFor(x => x.MaxStores).InclusiveBetween(1, 500);
    }
}

public sealed class CreatePlanCommandValidator : AbstractValidator<CreatePlanCommand>
{
    public CreatePlanCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.PriceYear).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxStores).InclusiveBetween(1, 500);
    }
}

public sealed class CreateAnnouncementCommandValidator : AbstractValidator<CreateAnnouncementCommand>
{
    public CreateAnnouncementCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

public sealed class CreateSupportTicketCommandValidator : AbstractValidator<CreateSupportTicketCommand>
{
    public CreateSupportTicketCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Contact).MaximumLength(40);
    }
}

public sealed class ListPlatformTenantsHandler : IRequestHandler<ListPlatformTenantsQuery, IReadOnlyList<TenantAdminDto>>
{
    private readonly IGymDbContext _db;
    public ListPlatformTenantsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<TenantAdminDto>> Handle(ListPlatformTenantsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Tenants.IgnoreQueryFilters().Where(item => !item.IsDeleted).OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(PlatformMaps.Tenant).ToList();
    }
}

public sealed class CreatePlatformTenantHandler : IRequestHandler<CreatePlatformTenantCommand, TenantAdminDto>
{
    private readonly IGymDbContext _db;
    private readonly IIdGenerator _ids;
    private readonly IPasswordHasher _passwords;

    public CreatePlatformTenantHandler(IGymDbContext db, IIdGenerator ids, IPasswordHasher passwords)
    {
        _db = db;
        _ids = ids;
        _passwords = passwords;
    }

    public async Task<TenantAdminDto> Handle(CreatePlatformTenantCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim();
        if (await _db.Tenants.IgnoreQueryFilters().AnyAsync(item => item.Code == code && !item.IsDeleted, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "租户编码已存在");
        if (!await _db.Plans.AnyAsync(item => item.Code == request.Plan && item.Status == Statuses.Active, cancellationToken))
            throw new BusinessException(ErrorCodes.ValidationFailed, "套餐不存在");

        var tenantId = _ids.Next();
        var tenant = new Tenant
        {
            Id = tenantId,
            TenantId = tenantId,
            Code = code,
            Name = request.Name.Trim(),
            Plan = request.Plan.Trim(),
            ExpireAt = request.ExpireAt,
            Status = Statuses.Active,
            ContactPhone = request.ContactPhone?.Trim(),
            MaxStores = request.MaxStores
        };
        _db.Tenants.Add(tenant);

        var storeId = _ids.Next();
        _db.Stores.Add(new Store
        {
            Id = storeId,
            TenantId = tenantId,
            StoreId = storeId,
            Name = "总店",
            Status = Statuses.Active
        });

        if (!string.IsNullOrWhiteSpace(request.AdminUserName))
        {
            var roleId = _ids.Next();
            _db.Roles.Add(new Role { Id = roleId, TenantId = tenantId, StoreId = storeId, Code = RoleCodes.Boss, Name = "老板" });
            var permissions = await _db.Permissions.AsNoTracking().ToListAsync(cancellationToken);
            foreach (var permission in permissions)
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    Id = _ids.Next(),
                    TenantId = tenantId,
                    StoreId = storeId,
                    RoleId = roleId,
                    PermissionId = permission.Id
                });
            }

            var userId = _ids.Next();
            _db.Users.Add(new User
            {
                Id = userId,
                TenantId = tenantId,
                StoreId = storeId,
                UserName = request.AdminUserName.Trim(),
                DisplayName = string.IsNullOrWhiteSpace(request.AdminDisplayName) ? request.AdminUserName.Trim() : request.AdminDisplayName.Trim(),
                PasswordHash = _passwords.Hash(request.AdminPassword!),
                Status = Statuses.Active
            });
            _db.UserRoles.Add(new UserRole { Id = _ids.Next(), TenantId = tenantId, StoreId = storeId, UserId = userId, RoleId = roleId });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Tenant(tenant);
    }
}

public sealed class UpdatePlatformTenantHandler : IRequestHandler<UpdatePlatformTenantCommand, TenantAdminDto>
{
    private readonly IGymDbContext _db;
    public UpdatePlatformTenantHandler(IGymDbContext db) => _db = db;

    public async Task<TenantAdminDto> Handle(UpdatePlatformTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await Require(request.Id, cancellationToken);
        if (!await _db.Plans.AnyAsync(item => item.Code == request.Plan && item.Status == Statuses.Active, cancellationToken))
            throw new BusinessException(ErrorCodes.ValidationFailed, "套餐不存在");
        tenant.Name = request.Name.Trim();
        tenant.Plan = request.Plan.Trim();
        tenant.ExpireAt = request.ExpireAt;
        tenant.MaxStores = request.MaxStores;
        tenant.ContactPhone = request.ContactPhone?.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Tenant(tenant);
    }

    private async Task<Tenant> Require(long id, CancellationToken cancellationToken) =>
        await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.Id == id && !item.IsDeleted, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "租户不存在");
}

public sealed class ChangePlatformTenantStatusHandler : IRequestHandler<ChangePlatformTenantStatusCommand, TenantAdminDto>
{
    private readonly IGymDbContext _db;
    public ChangePlatformTenantStatusHandler(IGymDbContext db) => _db = db;

    public async Task<TenantAdminDto> Handle(ChangePlatformTenantStatusCommand request, CancellationToken cancellationToken)
    {
        if (request.Status is not (Statuses.Active or Statuses.Disabled))
            throw new BusinessException(ErrorCodes.ValidationFailed, "状态只能是 active 或 disabled");
        var tenant = await _db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.Id == request.Id && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "租户不存在");
        if (tenant.Code == "platform" && request.Status == Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "不能停用平台租户");
        tenant.Status = request.Status;
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Tenant(tenant);
    }
}

public sealed class ListPlansHandler : IRequestHandler<ListPlansQuery, IReadOnlyList<PlanDto>>
{
    private readonly IGymDbContext _db;
    public ListPlansHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PlanDto>> Handle(ListPlansQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Plans.AsNoTracking().ToListAsync(cancellationToken);
        return rows.OrderBy(item => item.Code, StringComparer.Ordinal).Select(PlatformMaps.Plan).ToList();
    }
}

public sealed class CreatePlanHandler : IRequestHandler<CreatePlanCommand, PlanDto>
{
    private readonly IGymDbContext _db;
    public CreatePlanHandler(IGymDbContext db) => _db = db;

    public async Task<PlanDto> Handle(CreatePlanCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim();
        if (await _db.Plans.AnyAsync(item => item.Code == code, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "套餐编码已存在");
        var plan = new Plan
        {
            Code = code,
            Name = request.Name.Trim(),
            PriceYear = request.PriceYear,
            MaxStores = request.MaxStores,
            Features = request.Features,
            Status = Statuses.Active
        };
        _db.Plans.Add(plan);
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Plan(plan);
    }
}

public sealed class ListAnnouncementsHandler : IRequestHandler<ListAnnouncementsQuery, IReadOnlyList<AnnouncementDto>>
{
    private readonly IGymDbContext _db;
    public ListAnnouncementsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<AnnouncementDto>> Handle(ListAnnouncementsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Announcements.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(PlatformMaps.Announcement).ToList();
    }
}

public sealed class CreateAnnouncementHandler : IRequestHandler<CreateAnnouncementCommand, AnnouncementDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public CreateAnnouncementHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<AnnouncementDto> Handle(CreateAnnouncementCommand request, CancellationToken cancellationToken)
    {
        var item = new Announcement
        {
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            Status = "published",
            PublishAt = request.PublishAt ?? _time.GetUtcNow().UtcDateTime,
            ExpireAt = request.ExpireAt
        };
        _db.Announcements.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Announcement(item);
    }
}

public sealed class ListPlatformTicketsHandler : IRequestHandler<ListPlatformTicketsQuery, IReadOnlyList<TicketDto>>
{
    private readonly IGymDbContext _db;
    public ListPlatformTicketsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<TicketDto>> Handle(ListPlatformTicketsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.SupportTickets.IgnoreQueryFilters().Where(item => !item.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(item => item.Status == status);
        }

        var rows = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(PlatformMaps.Ticket).ToList();
    }
}

public sealed class UpdatePlatformTicketHandler : IRequestHandler<UpdatePlatformTicketCommand, TicketDto>
{
    private readonly IGymDbContext _db;
    public UpdatePlatformTicketHandler(IGymDbContext db) => _db = db;

    public async Task<TicketDto> Handle(UpdatePlatformTicketCommand request, CancellationToken cancellationToken)
    {
        if (!TicketStatuses.All.Contains(request.Status))
            throw new BusinessException(ErrorCodes.ValidationFailed, "工单状态无效");
        var ticket = await _db.SupportTickets.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.Id == request.Id && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "工单不存在");
        ticket.Status = request.Status;
        if (request.Reply is not null)
            ticket.Reply = request.Reply.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Ticket(ticket);
    }
}

public sealed class CreateSupportTicketHandler : IRequestHandler<CreateSupportTicketCommand, TicketDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateSupportTicketHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<TicketDto> Handle(CreateSupportTicketCommand request, CancellationToken cancellationToken)
    {
        if (_tenant.Actor == "member")
            throw new BusinessException(ErrorCodes.PermissionDenied, "无权限");
        var ticket = new SupportTicket
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            Contact = request.Contact?.Trim(),
            Status = TicketStatuses.Open,
            CreatedBy = _tenant.UserId
        };
        _db.SupportTickets.Add(ticket);
        await _db.SaveChangesAsync(cancellationToken);
        return PlatformMaps.Ticket(ticket);
    }
}

public sealed class ListSupportTicketsHandler : IRequestHandler<ListSupportTicketsQuery, IReadOnlyList<TicketDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public ListSupportTicketsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<TicketDto>> Handle(ListSupportTicketsQuery request, CancellationToken cancellationToken)
    {
        if (_tenant.Actor == "member")
            throw new BusinessException(ErrorCodes.PermissionDenied, "无权限");
        var rows = await _db.SupportTickets.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(PlatformMaps.Ticket).ToList();
    }
}

internal static class PlatformMaps
{
    public static TenantAdminDto Tenant(Tenant item) => new(item.Id, item.Code, item.Name, item.Plan, item.ExpireAt, item.Status, item.ContactPhone, item.MaxStores, item.CreatedAt);

    public static PlanDto Plan(Plan item) => new(item.Id, item.Code, item.Name, item.PriceYear, item.MaxStores, item.Features, item.Status);

    public static AnnouncementDto Announcement(Announcement item) => new(item.Id, item.Title, item.Content, item.Status, item.PublishAt, item.ExpireAt, item.CreatedAt);

    public static TicketDto Ticket(SupportTicket item) => new(item.Id, item.TenantId, item.StoreId, item.Title, item.Content, item.Contact, item.Status, item.Reply, item.CreatedAt);
}
