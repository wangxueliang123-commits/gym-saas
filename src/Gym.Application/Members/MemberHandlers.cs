using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Common;
using Gym.Domain.Cards;
using Gym.Domain.Checkins;
using Gym.Domain.Members;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Members;

public class MemberListRequest
{
    public string? Keyword { get; set; }
    public string? Status { get; set; }
    public long? OwnerSalesId { get; set; }
    public long? TagId { get; set; }
    public DateTime? ExpireBefore { get; set; }
    public int? BirthdayMonth { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Sort { get; set; }
}

public record MemberDto(
    long Id,
    string Name,
    string Phone,
    int Gender,
    DateTime? Birthday,
    string? AvatarUrl,
    string? Source,
    long? OwnerSalesId,
    long? OwnerCoachId,
    string Status,
    string? QrCode,
    string? EmergencyContact,
    DateTime CreatedAt);

public record MemberCardBriefDto(
    long Id,
    string CardNo,
    string? CardName,
    string Status,
    int? RemainTimes,
    DateTime? EndAt);

public record CheckinBriefDto(long Id, string Method, DateTime CheckinAt, DateTime? CheckoutAt);

public record TagDto(long Id, string Name);

public record MemberBookingDto(string Kind, long Id, string Title, DateTime StartAt, string Status);

public record MemberDetailDto(
    long Id,
    string Name,
    string Phone,
    int Gender,
    DateTime? Birthday,
    string? AvatarUrl,
    string? Source,
    long? OwnerSalesId,
    long? OwnerCoachId,
    string Status,
    string? QrCode,
    string? EmergencyContact,
    DateTime CreatedAt,
    IReadOnlyList<MemberCardBriefDto> Cards,
    IReadOnlyList<CheckinBriefDto> RecentCheckins,
    IReadOnlyList<MemberBookingDto> Bookings,
    IReadOnlyList<TagDto> Tags,
    string? Remark,
    string? HealthContent);

public record CreateMemberCommand(
    string Name,
    string Phone,
    int Gender,
    DateTime? Birthday,
    string? AvatarUrl,
    string? Source,
    long? OwnerSalesId,
    long? OwnerCoachId,
    string? EmergencyContact,
    string? Remark,
    List<long>? TagIds,
    string? HealthContent = null) : IRequest<MemberDto>;

public record UpdateMemberCommand(
    long Id,
    string Name,
    string? Phone,
    int Gender,
    DateTime? Birthday,
    string? AvatarUrl,
    string? Source,
    long? OwnerSalesId,
    long? OwnerCoachId,
    string? EmergencyContact,
    string? Remark,
    string? Status,
    string? HealthContent = null) : IRequest<MemberDto>;

public record DeleteMemberCommand(long Id) : IRequest<long>;

public record GetMemberQuery(long Id) : IRequest<MemberDetailDto>;

public record ListMembersQuery(MemberListRequest Request) : IRequest<PagedResult<MemberDto>>;

public sealed class CreateMemberCommandValidator : AbstractValidator<CreateMemberCommand>
{
    public CreateMemberCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Phone).Matches(@"^1\d{10}$").WithMessage("手机号格式不正确");
        RuleFor(x => x.Gender).InclusiveBetween(0, 2).WithMessage("性别取值无效");
    }
}

public sealed class UpdateMemberCommandValidator : AbstractValidator<UpdateMemberCommand>
{
    public UpdateMemberCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Phone).Must(phone => string.IsNullOrWhiteSpace(phone) || System.Text.RegularExpressions.Regex.IsMatch(phone, @"^1\d{10}$")).WithMessage("手机号格式不正确");
        RuleFor(x => x.Gender).InclusiveBetween(0, 2).WithMessage("性别取值无效");
        RuleFor(x => x.Status)
            .Must(status => string.IsNullOrWhiteSpace(status) || status is Statuses.Active or Statuses.Blacklist or Statuses.Disabled)
            .WithMessage("状态只能是 active、blacklist 或 disabled");
    }
}

public sealed class ListMembersHandler : IRequestHandler<ListMembersQuery, PagedResult<MemberDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;

    public ListMembersHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<PagedResult<MemberDto>> Handle(ListMembersQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var members = _db.Members.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            var hash = _phones.Hash(keyword);
            members = members.Where(m => m.Name.Contains(keyword) || m.PhoneHash == hash || m.QrCode == keyword);
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
            members = members.Where(m => m.Status == request.Status);
        if (request.OwnerSalesId is not null)
            members = members.Where(m => m.OwnerSalesId == request.OwnerSalesId);
        if (request.TagId is not null)
            members = members.Where(m => _db.MemberTagLinks.Any(l => l.MemberId == m.Id && l.TagId == request.TagId));
        if (request.ExpireBefore is not null)
        {
            var deadline = request.ExpireBefore.Value;
            members = members.Where(m => _db.MemberCards.Any(c => c.MemberId == m.Id && c.EndAt != null && c.EndAt <= deadline));
        }

        if (request.BirthdayMonth is >= 1 and <= 12)
        {
            var month = request.BirthdayMonth.Value;
            members = members.Where(m => m.Birthday != null && m.Birthday.Value.Month == month);
        }

        members = ApplySort(members, request.Sort);
        var total = await members.CountAsync(cancellationToken);
        var pageItems = await members.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<MemberDto>
        {
            Items = pageItems.Select(m => ToDto(m, _tenant, _phones)).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    private static IQueryable<Member> ApplySort(IQueryable<Member> query, string? sort)
    {
        var field = "createdat";
        var desc = true;
        if (!string.IsNullOrWhiteSpace(sort))
        {
            var parts = sort.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            field = parts[0].Replace("_", "", StringComparison.Ordinal).ToLowerInvariant();
            if (parts.Length > 1)
                desc = !parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase);
        }

        return (field, desc) switch
        {
            ("name", true) => query.OrderByDescending(m => m.Name),
            ("name", false) => query.OrderBy(m => m.Name),
            ("createdat", false) => query.OrderBy(m => m.CreatedAt),
            _ => query.OrderByDescending(m => m.CreatedAt)
        };
    }

    internal static MemberDto ToDto(Member member, ITenantContext tenant, IPhoneProtector phones) => new(
        member.Id,
        member.Name,
        MemberMapper.DisplayPhone(member, tenant, phones),
        member.Gender,
        member.Birthday,
        member.AvatarUrl,
        member.Source,
        member.OwnerSalesId,
        member.OwnerCoachId,
        member.Status,
        member.QrCode,
        member.EmergencyContact,
        member.CreatedAt);
}

public sealed class GetMemberHandler : IRequestHandler<GetMemberQuery, MemberDetailDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;

    public GetMemberHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<MemberDetailDto> Handle(GetMemberQuery request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");

        var cards = await (
            from card in _db.MemberCards.AsNoTracking()
            join type in _db.CardTypes.AsNoTracking() on card.CardTypeId equals type.Id into types
            from type in types.DefaultIfEmpty()
            where card.MemberId == member.Id
            orderby card.CreatedAt descending
            select new MemberCardBriefDto(card.Id, card.CardNo, type != null ? type.Name : null, card.Status, card.RemainTimes, card.EndAt)
        ).ToListAsync(cancellationToken);

        var checkins = await _db.Checkins.AsNoTracking()
            .Where(c => c.MemberId == member.Id)
            .OrderByDescending(c => c.CheckinAt)
            .Take(10)
            .Select(c => new CheckinBriefDto(c.Id, c.Method, c.CheckinAt, c.CheckoutAt))
            .ToListAsync(cancellationToken);

        var tags = await (
            from link in _db.MemberTagLinks.AsNoTracking()
            join tag in _db.MemberTags.AsNoTracking() on link.TagId equals tag.Id
            where link.MemberId == member.Id
            orderby tag.Name
            select new TagDto(tag.Id, tag.Name)).ToListAsync(cancellationToken);

        var health = await _db.HealthDeclarations.AsNoTracking()
            .Where(item => item.MemberId == member.Id)
            .OrderByDescending(item => item.SignedAt)
            .Select(item => item.Content)
            .FirstOrDefaultAsync(cancellationToken);

        var classBookings = await (
            from booking in _db.ClassBookings.AsNoTracking()
            join schedule in _db.ClassSchedules.AsNoTracking() on booking.ScheduleId equals schedule.Id
            join template in _db.CourseTemplates.AsNoTracking() on schedule.CourseTemplateId equals template.Id into templates
            from template in templates.DefaultIfEmpty()
            where booking.MemberId == member.Id
            orderby schedule.StartAt descending
            select new MemberBookingDto("class", booking.Id, template != null ? template.Name : "团课", schedule.StartAt, booking.Status)
        ).Take(20).ToListAsync(cancellationToken);

        var ptBookings = await _db.PtLessons.AsNoTracking()
            .Where(item => item.MemberId == member.Id)
            .OrderByDescending(item => item.StartAt)
            .Take(20)
            .Select(item => new MemberBookingDto("pt", item.Id, "私教课", item.StartAt, item.Status))
            .ToListAsync(cancellationToken);

        var bookings = classBookings.Concat(ptBookings).OrderByDescending(item => item.StartAt).Take(20).ToList();

        return new MemberDetailDto(
            member.Id,
            member.Name,
            MemberMapper.DisplayPhone(member, _tenant, _phones),
            member.Gender,
            member.Birthday,
            member.AvatarUrl,
            member.Source,
            member.OwnerSalesId,
            member.OwnerCoachId,
            member.Status,
            member.QrCode,
            member.EmergencyContact,
            member.CreatedAt,
            cards,
            checkins,
            bookings,
            tags,
            member.Remark,
            health);
    }
}

public sealed class CreateMemberHandler : IRequestHandler<CreateMemberCommand, MemberDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly IIdGenerator _ids;

    public CreateMemberHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, IIdGenerator ids)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _ids = ids;
    }

    public async Task<MemberDto> Handle(CreateMemberCommand request, CancellationToken cancellationToken)
    {
        var phone = request.Phone.Trim();
        var hash = _phones.Hash(phone);
        if (await _db.Members.AnyAsync(m => m.PhoneHash == hash, cancellationToken))
            throw new BusinessException(ErrorCodes.DuplicatePhone, "手机号已存在");

        if (request.TagIds is { Count: > 0 })
        {
            var ids = request.TagIds.Distinct().ToArray();
            var found = await _db.MemberTags.CountAsync(t => ids.Contains(t.Id), cancellationToken);
            if (found != ids.Length)
                throw new BusinessException(ErrorCodes.ValidationFailed, "标签不存在");
        }

        var member = new Member
        {
            Id = _ids.Next(),
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            PhoneEnc = _phones.Encrypt(phone),
            PhoneHash = hash,
            Gender = request.Gender,
            Birthday = request.Birthday,
            AvatarUrl = request.AvatarUrl,
            Source = string.IsNullOrWhiteSpace(request.Source) ? "walk_in" : request.Source,
            OwnerSalesId = request.OwnerSalesId,
            OwnerCoachId = request.OwnerCoachId,
            EmergencyContact = request.EmergencyContact,
            Remark = request.Remark,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        member.QrCode = $"MQR-{member.Id}";
        _db.Members.Add(member);
        if (!string.IsNullOrWhiteSpace(request.HealthContent))
        {
            _db.HealthDeclarations.Add(new HealthDeclaration
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                MemberId = member.Id,
                Content = request.HealthContent.Trim(),
                SignedAt = DateTime.UtcNow,
                CreatedBy = _tenant.UserId
            });
        }
        if (request.TagIds is { Count: > 0 })
        {
            foreach (var tagId in request.TagIds.Distinct())
            {
                _db.MemberTagLinks.Add(new MemberTagLink
                {
                    TenantId = _tenant.TenantId,
                    StoreId = _tenant.StoreId,
                    MemberId = member.Id,
                    TagId = tagId,
                    CreatedBy = _tenant.UserId
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ListMembersHandler.ToDto(member, _tenant, _phones);
    }
}

public sealed class UpdateMemberHandler : IRequestHandler<UpdateMemberCommand, MemberDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;

    public UpdateMemberHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<MemberDto> Handle(UpdateMemberCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var phone = request.Phone?.Trim();
        if (!string.IsNullOrWhiteSpace(phone) && !phone.Contains('*'))
        {
            var hash = _phones.Hash(phone);
            if (await _db.Members.AnyAsync(m => m.Id != member.Id && m.PhoneHash == hash, cancellationToken))
                throw new BusinessException(ErrorCodes.DuplicatePhone, "手机号已存在");
            member.PhoneEnc = _phones.Encrypt(phone);
            member.PhoneHash = hash;
        }

        member.Name = request.Name.Trim();
        member.Gender = request.Gender;
        member.Birthday = request.Birthday;
        member.AvatarUrl = request.AvatarUrl;
        member.Source = request.Source;
        member.OwnerSalesId = request.OwnerSalesId;
        member.OwnerCoachId = request.OwnerCoachId;
        member.EmergencyContact = request.EmergencyContact;
        member.Remark = request.Remark;
        if (!string.IsNullOrWhiteSpace(request.Status))
            member.Status = request.Status;
        if (request.HealthContent is not null)
        {
            var health = await _db.HealthDeclarations.FirstOrDefaultAsync(item => item.MemberId == member.Id, cancellationToken);
            if (health is null)
            {
                _db.HealthDeclarations.Add(new HealthDeclaration
                {
                    TenantId = member.TenantId,
                    StoreId = member.StoreId,
                    MemberId = member.Id,
                    Content = request.HealthContent.Trim(),
                    SignedAt = DateTime.UtcNow,
                    CreatedBy = _tenant.UserId
                });
            }
            else
            {
                health.Content = request.HealthContent.Trim();
                health.SignedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ListMembersHandler.ToDto(member, _tenant, _phones);
    }
}

public sealed class DeleteMemberHandler : IRequestHandler<DeleteMemberCommand, long>
{
    private readonly IGymDbContext _db;

    public DeleteMemberHandler(IGymDbContext db) => _db = db;

    public async Task<long> Handle(DeleteMemberCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        _db.Members.Remove(member);
        await _db.SaveChangesAsync(cancellationToken);
        return member.Id;
    }
}
