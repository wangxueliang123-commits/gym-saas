using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Members;
using Gym.Domain.Sales;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Sales;

public record LeadDto(
    long Id,
    string Name,
    string? Phone,
    string? Source,
    long? OwnerId,
    string? OwnerName,
    string Stage,
    DateTime? NextFollowAt,
    DateTime CreatedAt);

public record LeadFollowUpDto(long Id, string Content, string? Method, DateTime FollowAt, DateTime CreatedAt);

public record LeadDetailDto(LeadDto Lead, IReadOnlyList<LeadFollowUpDto> FollowUps);

public record FunnelItemDto(string Stage, int Count);

public record SalesOwnerDto(long Id, string Name, string? Position);

public record ConvertLeadResult(long MemberId, string Stage);

public record CreateLeadCommand(string Name, string? Phone, string? Source, DateTime? NextFollowAt) : IRequest<LeadDto>;

public record UpdateLeadCommand(long Id, string Name, string? Phone, string? Source, string Stage, DateTime? NextFollowAt) : IRequest<LeadDto>;

public record AssignLeadCommand(long Id, long OwnerId) : IRequest<LeadDto>;

public record AddLeadFollowUpCommand(long Id, string Content, string? Method, DateTime? NextFollowAt) : IRequest<LeadFollowUpDto>;

public record ConvertLeadCommand(long Id) : IRequest<ConvertLeadResult>;

public record GetLeadQuery(long Id) : IRequest<LeadDetailDto>;

public record ListLeadsQuery(string? Keyword, string? Stage, long? OwnerId, int Page, int PageSize) : IRequest<PagedResult<LeadDto>>;

public record LeadFunnelQuery : IRequest<IReadOnlyList<FunnelItemDto>>;

public record ListSalesOwnersQuery : IRequest<IReadOnlyList<SalesOwnerDto>>;

public sealed class CreateLeadCommandValidator : AbstractValidator<CreateLeadCommand>
{
    public CreateLeadCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Phone).Must(phone => string.IsNullOrWhiteSpace(phone) || System.Text.RegularExpressions.Regex.IsMatch(phone, @"^1\d{10}$"))
            .WithMessage("手机号格式不正确");
        RuleFor(x => x.Source).MaximumLength(50);
    }
}

public sealed class UpdateLeadCommandValidator : AbstractValidator<UpdateLeadCommand>
{
    public UpdateLeadCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Phone).Must(phone => string.IsNullOrWhiteSpace(phone) || phone.Contains('*') || System.Text.RegularExpressions.Regex.IsMatch(phone, @"^1\d{10}$"))
            .WithMessage("手机号格式不正确");
        RuleFor(x => x.Stage).Must(stage => LeadStages.All.Contains(stage)).WithMessage("线索阶段无效");
        RuleFor(x => x.Source).MaximumLength(50);
    }
}

public sealed class AssignLeadCommandValidator : AbstractValidator<AssignLeadCommand>
{
    public AssignLeadCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.OwnerId).GreaterThan(0).WithMessage("请选择销售");
    }
}

public sealed class AddLeadFollowUpCommandValidator : AbstractValidator<AddLeadFollowUpCommand>
{
    public AddLeadFollowUpCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(1000).WithMessage("跟进内容不能为空");
        RuleFor(x => x.Method).MaximumLength(20);
    }
}

public sealed class ListLeadsHandler : IRequestHandler<ListLeadsQuery, PagedResult<LeadDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public ListLeadsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<PagedResult<LeadDto>> Handle(ListLeadsQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var query = _db.Leads.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Stage))
            query = query.Where(item => item.Stage == request.Stage);
        if (request.OwnerId is not null)
            query = query.Where(item => item.OwnerId == request.OwnerId);
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(item => item.Name.Contains(keyword) || (item.Phone != null && item.Phone.Contains(keyword)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, rows.Select(item => item.OwnerId), cancellationToken);
        return new PagedResult<LeadDto>
        {
            Items = rows.Select(item => LeadMaps.ToDto(item, names, _tenant)).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

public sealed class GetLeadHandler : IRequestHandler<GetLeadQuery, LeadDetailDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GetLeadHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadDetailDto> Handle(GetLeadQuery request, CancellationToken cancellationToken)
    {
        var lead = await LeadMaps.Require(_db, request.Id, cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, [lead.OwnerId], cancellationToken);
        var followUps = await _db.LeadFollowUps.AsNoTracking()
            .Where(item => item.LeadId == lead.Id)
            .OrderByDescending(item => item.FollowAt)
            .Select(item => new LeadFollowUpDto(item.Id, item.Content, item.Method, item.FollowAt, item.CreatedAt))
            .ToListAsync(cancellationToken);
        return new LeadDetailDto(LeadMaps.ToDto(lead, names, _tenant), followUps);
    }
}

public sealed class CreateLeadHandler : IRequestHandler<CreateLeadCommand, LeadDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateLeadHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadDto> Handle(CreateLeadCommand request, CancellationToken cancellationToken)
    {
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        await LeadMaps.EnsurePhoneAvailable(_db, phone, null, cancellationToken);
        var lead = new Lead
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Phone = phone,
            Source = string.IsNullOrWhiteSpace(request.Source) ? null : request.Source.Trim(),
            Stage = LeadStages.New,
            NextFollowAt = request.NextFollowAt,
            CreatedBy = _tenant.UserId
        };
        _db.Leads.Add(lead);
        await _db.SaveChangesAsync(cancellationToken);
        return LeadMaps.ToDto(lead, new Dictionary<long, string>(), _tenant);
    }
}

public sealed class UpdateLeadHandler : IRequestHandler<UpdateLeadCommand, LeadDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateLeadHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadDto> Handle(UpdateLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await LeadMaps.Require(_db, request.Id, cancellationToken);
        if (request.Stage == LeadStages.Won && lead.Stage != LeadStages.Won)
            throw new BusinessException(ErrorCodes.Conflict, "请通过转化成交");
        if (lead.Stage == LeadStages.Won && request.Stage != LeadStages.Won)
            throw new BusinessException(ErrorCodes.Conflict, "已成交的线索不能改回其他阶段");

        if (!string.IsNullOrWhiteSpace(request.Phone) && !request.Phone.Contains('*'))
        {
            var phone = request.Phone.Trim();
            await LeadMaps.EnsurePhoneAvailable(_db, phone, lead.Id, cancellationToken);
            lead.Phone = phone;
        }

        lead.Name = request.Name.Trim();
        lead.Source = string.IsNullOrWhiteSpace(request.Source) ? null : request.Source.Trim();
        lead.Stage = request.Stage;
        lead.NextFollowAt = request.NextFollowAt;
        if (request.Stage == LeadStages.Pool)
            lead.OwnerId = null;
        await _db.SaveChangesAsync(cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, [lead.OwnerId], cancellationToken);
        return LeadMaps.ToDto(lead, names, _tenant);
    }
}

public sealed class AssignLeadHandler : IRequestHandler<AssignLeadCommand, LeadDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public AssignLeadHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadDto> Handle(AssignLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await LeadMaps.Require(_db, request.Id, cancellationToken);
        if (lead.Stage == LeadStages.Won)
            throw new BusinessException(ErrorCodes.Conflict, "已成交的线索不能分配");
        if (!await _db.Employees.AnyAsync(item => item.Id == request.OwnerId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "销售不存在");

        lead.OwnerId = request.OwnerId;
        if (lead.Stage is LeadStages.New or LeadStages.Pool)
            lead.Stage = LeadStages.Following;
        await _db.SaveChangesAsync(cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, [lead.OwnerId], cancellationToken);
        return LeadMaps.ToDto(lead, names, _tenant);
    }
}

public sealed class AddLeadFollowUpHandler : IRequestHandler<AddLeadFollowUpCommand, LeadFollowUpDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public AddLeadFollowUpHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<LeadFollowUpDto> Handle(AddLeadFollowUpCommand request, CancellationToken cancellationToken)
    {
        var lead = await LeadMaps.Require(_db, request.Id, cancellationToken);
        if (lead.Stage == LeadStages.Won)
            throw new BusinessException(ErrorCodes.Conflict, "已成交的线索不能继续跟进");
        var now = _time.GetUtcNow().UtcDateTime;
        var follow = new LeadFollowUp
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            LeadId = lead.Id,
            Content = request.Content.Trim(),
            Method = string.IsNullOrWhiteSpace(request.Method) ? null : request.Method.Trim(),
            FollowAt = now,
            CreatedBy = _tenant.UserId
        };
        if (request.NextFollowAt is not null)
            lead.NextFollowAt = request.NextFollowAt;
        if (lead.Stage == LeadStages.New)
            lead.Stage = LeadStages.Following;
        _db.LeadFollowUps.Add(follow);
        await _db.SaveChangesAsync(cancellationToken);
        return new LeadFollowUpDto(follow.Id, follow.Content, follow.Method, follow.FollowAt, follow.CreatedAt == default ? now : follow.CreatedAt);
    }
}

public sealed class ConvertLeadHandler : IRequestHandler<ConvertLeadCommand, ConvertLeadResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly IIdGenerator _ids;

    public ConvertLeadHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, IIdGenerator ids)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _ids = ids;
    }

    public async Task<ConvertLeadResult> Handle(ConvertLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await LeadMaps.Require(_db, request.Id, cancellationToken);
        if (lead.Stage == LeadStages.Won)
            throw new BusinessException(ErrorCodes.Conflict, "线索已转化");
        if (string.IsNullOrWhiteSpace(lead.Phone) || !System.Text.RegularExpressions.Regex.IsMatch(lead.Phone, @"^1\d{10}$"))
            throw new BusinessException(ErrorCodes.ValidationFailed, "转化需要有效手机号");

        var hash = _phones.Hash(lead.Phone);
        if (await _db.Members.AnyAsync(item => item.PhoneHash == hash, cancellationToken))
            throw new BusinessException(ErrorCodes.DuplicatePhone, "手机号已存在");

        long? salesUserId = null;
        if (lead.OwnerId is long ownerId)
            salesUserId = await _db.Employees.Where(item => item.Id == ownerId).Select(item => (long?)item.UserId).FirstOrDefaultAsync(cancellationToken);

        var member = new Member
        {
            Id = _ids.Next(),
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = lead.Name,
            PhoneEnc = _phones.Encrypt(lead.Phone),
            PhoneHash = hash,
            Gender = 0,
            Source = string.IsNullOrWhiteSpace(lead.Source) ? "lead" : lead.Source,
            OwnerSalesId = salesUserId,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        member.QrCode = $"MQR-{member.Id}";
        _db.Members.Add(member);
        lead.Stage = LeadStages.Won;
        await _db.SaveChangesAsync(cancellationToken);
        return new ConvertLeadResult(member.Id, lead.Stage);
    }
}

public sealed class LeadFunnelHandler : IRequestHandler<LeadFunnelQuery, IReadOnlyList<FunnelItemDto>>
{
    private readonly IGymDbContext _db;
    public LeadFunnelHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<FunnelItemDto>> Handle(LeadFunnelQuery request, CancellationToken cancellationToken)
    {
        var counts = await _db.Leads.AsNoTracking()
            .GroupBy(item => item.Stage)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var map = counts.ToDictionary(item => item.Key, item => item.Count);
        return LeadStages.All.Select(stage => new FunnelItemDto(stage, map.GetValueOrDefault(stage))).ToList();
    }
}

public sealed class ListSalesOwnersHandler : IRequestHandler<ListSalesOwnersQuery, IReadOnlyList<SalesOwnerDto>>
{
    private readonly IGymDbContext _db;
    public ListSalesOwnersHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<SalesOwnerDto>> Handle(ListSalesOwnersQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from employee in _db.Employees.AsNoTracking()
            join user in _db.Users.AsNoTracking() on employee.UserId equals user.Id
            orderby user.DisplayName, user.UserName
            select new { employee.Id, user.DisplayName, user.UserName, employee.Position }).ToListAsync(cancellationToken);
        return rows.Select(row => new SalesOwnerDto(
            row.Id,
            string.IsNullOrWhiteSpace(row.DisplayName) ? row.UserName : row.DisplayName,
            row.Position)).ToList();
    }
}

internal static class LeadMaps
{
    public static async Task<Lead> Require(IGymDbContext db, long id, CancellationToken cancellationToken) =>
        await db.Leads.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "线索不存在");

    public static async Task EnsurePhoneAvailable(IGymDbContext db, string? phone, long? exceptId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return;
        var exists = await db.Leads.AnyAsync(item => item.Phone == phone && item.Id != exceptId, cancellationToken);
        if (exists)
            throw new BusinessException(ErrorCodes.DuplicatePhone, "手机号已存在");
    }

    public static async Task<Dictionary<long, string>> OwnerNames(IGymDbContext db, IEnumerable<long?> ownerIds, CancellationToken cancellationToken)
    {
        var ids = ownerIds.Where(item => item is not null).Select(item => item!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, string>();
        var rows = await (
            from employee in db.Employees.AsNoTracking()
            join user in db.Users.AsNoTracking() on employee.UserId equals user.Id
            where ids.Contains(employee.Id)
            select new { employee.Id, user.DisplayName, user.UserName }).ToListAsync(cancellationToken);
        return rows.ToDictionary(item => item.Id, item => string.IsNullOrWhiteSpace(item.DisplayName) ? item.UserName : item.DisplayName);
    }

    public static LeadDto ToDto(Lead lead, IReadOnlyDictionary<long, string> names, ITenantContext tenant) => new(
        lead.Id,
        lead.Name,
        DisplayPhone(lead.Phone, tenant),
        lead.Source,
        lead.OwnerId,
        lead.OwnerId is long ownerId ? names.GetValueOrDefault(ownerId) : null,
        lead.Stage,
        lead.NextFollowAt,
        lead.CreatedAt);

    private static string? DisplayPhone(string? phone, ITenantContext tenant)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;
        return tenant.HasPermission(PermissionCodes.MemberViewSensitive) ? phone : PhoneMask.Apply(phone);
    }
}
