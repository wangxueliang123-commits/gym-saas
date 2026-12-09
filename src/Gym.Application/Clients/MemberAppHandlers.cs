using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Cards;
using Gym.Application.Checkins;
using Gym.Application.Classes;
using Gym.Application.Contracts;
using Gym.Application.Finance;
using Gym.Application.Marketing;
using Gym.Domain.Classes;
using Gym.Domain.Finance;
using Gym.Domain.Members;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public record MemberStoreDto(long Id, string Name, string? Address, string? Phone, string? BusinessHours);

public record MemberCampaignDto(long Id, string Name, string Type, DateTime? StartAt, DateTime? EndAt);

public record MemberHomeDto(
    string StoreName,
    int UnusedCoupons,
    int Points,
    IReadOnlyList<MemberCampaignDto> Campaigns,
    IReadOnlyList<ClassScheduleDto> Schedules);

public record MemberProfileDto(long Id, string Name, string? Phone, int Gender, string? AvatarUrl, bool NeedBindPhone);

public record UpdateMemberProfileCommand(string Name, int Gender, string? AvatarUrl) : IRequest<MemberProfileDto>;

public record BindMemberPhoneCommand(string Phone) : IRequest<MemberProfileDto>;

public record EntryCodeDto(string Code, DateTime ExpireAt, int ExpiresIn);

public record MemberBookingDto(long Id, long ScheduleId, string CourseName, DateTime StartAt, DateTime EndAt, string Status);

public record MemberCoachDto(long Id, string Name, string? Position);

public record CoachTimeSlotDto(DateTime StartAt, DateTime EndAt);

public record MemberOrderDto(long Id, string OrderNo, string OrderType, decimal TotalAmount, decimal DiscountAmount, decimal PaidAmount, string Status, DateTime CreatedAt);

public record MemberCreateOrderCommand(long CardTypeId) : IRequest<MemberOrderDto>;

public record WxPayParamsDto(string AppId, string TimeStamp, string NonceStr, string Package, string SignType, string PaySign);

public record MemberContractDto(long Id, string? TemplateName, string? Content, string? FileUrl, DateTime? SignedAt, string Status);

public record BodyTestDto(long Id, decimal? Height, decimal? Weight, decimal? BodyFat, decimal? MuscleMass, DateTime TestAt, IReadOnlyList<string> Photos);

public record MemberPointsDto(int Balance, IReadOnlyList<PointLedgerDto> Items);

public record ListMemberStoresQuery : IRequest<IReadOnlyList<MemberStoreDto>>;

public record GetMemberHomeQuery : IRequest<MemberHomeDto>;

public record GetMemberProfileQuery : IRequest<MemberProfileDto>;

public record GetEntryCodeQuery : IRequest<EntryCodeDto>;

public record ListMemberCardTypesQuery : IRequest<IReadOnlyList<CardTypeDto>>;

public record MemberBookClassCommand(long ScheduleId) : IRequest<ClassBookingDto>;

public record MemberCancelBookingCommand(long Id) : IRequest<ClassBookingDto>;

public record ListMemberBookingsQuery : IRequest<IReadOnlyList<MemberBookingDto>>;

public record ListMemberSchedulesQuery(DateTime? From, DateTime? To) : IRequest<IReadOnlyList<ClassScheduleDto>>;

public record ListMemberCoachesQuery : IRequest<IReadOnlyList<MemberCoachDto>>;

public record ListCoachSlotsQuery(long CoachId) : IRequest<IReadOnlyList<CoachTimeSlotDto>>;

public record MemberBookPtCommand(long CoachId, DateTime StartAt, string? Note) : IRequest<PtLessonDto>;

public record MemberConfirmPtCommand(long Id, string Code) : IRequest<PtLessonDto>;

public record ListMemberBodyTestsQuery : IRequest<IReadOnlyList<BodyTestDto>>;

public record CreateMemberOrderQuery(long Id) : IRequest<WxPayParamsDto>;

public record ListMemberOrdersQuery : IRequest<IReadOnlyList<MemberOrderDto>>;

public record ListMemberContractsQuery : IRequest<IReadOnlyList<MemberContractDto>>;

public record MemberSignContractCommand(long Id) : IRequest<MemberContractDto>;

public sealed class UpdateMemberProfileCommandValidator : AbstractValidator<UpdateMemberProfileCommand>
{
    public UpdateMemberProfileCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Gender).InclusiveBetween(0, 2).WithMessage("性别取值无效");
        RuleFor(x => x.AvatarUrl).MaximumLength(500);
    }
}

public sealed class BindMemberPhoneCommandValidator : AbstractValidator<BindMemberPhoneCommand>
{
    public BindMemberPhoneCommandValidator() =>
        RuleFor(x => x.Phone).Matches(@"^1\d{10}$").WithMessage("手机号格式不正确");
}

public sealed class MemberBookClassCommandValidator : AbstractValidator<MemberBookClassCommand>
{
    public MemberBookClassCommandValidator() => RuleFor(x => x.ScheduleId).GreaterThan(0);
}

public sealed class MemberCancelBookingCommandValidator : AbstractValidator<MemberCancelBookingCommand>
{
    public MemberCancelBookingCommandValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class ListCoachSlotsQueryValidator : AbstractValidator<ListCoachSlotsQuery>
{
    public ListCoachSlotsQueryValidator() => RuleFor(x => x.CoachId).GreaterThan(0);
}

public sealed class MemberBookPtCommandValidator : AbstractValidator<MemberBookPtCommand>
{
    public MemberBookPtCommandValidator()
    {
        RuleFor(x => x.CoachId).GreaterThan(0).WithMessage("请选择教练");
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写上课时间");
        RuleFor(x => x.Note).MaximumLength(200);
    }
}

public sealed class MemberConfirmPtCommandValidator : AbstractValidator<MemberConfirmPtCommand>
{
    public MemberConfirmPtCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Code).NotEmpty().WithMessage("请填写确认码");
    }
}

public sealed class MemberCreateOrderCommandValidator : AbstractValidator<MemberCreateOrderCommand>
{
    public MemberCreateOrderCommandValidator() => RuleFor(x => x.CardTypeId).GreaterThan(0).WithMessage("请选择卡种");
}

public sealed class CreateMemberOrderQueryValidator : AbstractValidator<CreateMemberOrderQuery>
{
    public CreateMemberOrderQueryValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class MemberSignContractCommandValidator : AbstractValidator<MemberSignContractCommand>
{
    public MemberSignContractCommandValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class ListMemberStoresHandler : IRequestHandler<ListMemberStoresQuery, IReadOnlyList<MemberStoreDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberStoresHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberStoreDto>> Handle(ListMemberStoresQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await _db.Stores.IgnoreQueryFilters()
            .Where(item => item.TenantId == _tenant.TenantId && !item.IsDeleted && item.Status == Statuses.Active)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new MemberStoreDto(item.Id, item.Name, item.Address, item.Phone, item.BusinessHours)).ToList();
    }
}

public sealed class GetMemberHomeHandler : IRequestHandler<GetMemberHomeQuery, MemberHomeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public GetMemberHomeHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberHomeDto> Handle(GetMemberHomeQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var now = _time.GetUtcNow().UtcDateTime;
        var store = await _db.Stores.IgnoreQueryFilters()
            .Where(item => item.Id == _tenant.StoreId && !item.IsDeleted)
            .Select(item => item.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "";
        var unused = await _db.MemberCoupons.CountAsync(item => item.MemberId == _tenant.UserId && item.Status == CouponStatuses.Unused, cancellationToken);
        var points = await PointBook.Balance(_db, _tenant.UserId, cancellationToken);
        var campaigns = await _db.Campaigns.AsNoTracking()
            .Where(item => item.Status == CampaignStatuses.Online && (item.EndAt == null || item.EndAt >= now))
            .OrderByDescending(item => item.StartAt)
            .Take(5)
            .Select(item => new MemberCampaignDto(item.Id, item.Name, item.Type, item.StartAt, item.EndAt))
            .ToListAsync(cancellationToken);
        var schedules = await _db.ClassSchedules.AsNoTracking()
            .Where(item => item.Status == ClassRules.Scheduled && item.StartAt > now)
            .OrderBy(item => item.StartAt)
            .Take(5)
            .ToListAsync(cancellationToken);
        var mapped = await MapSchedules(_db, schedules, cancellationToken);
        return new MemberHomeDto(store, unused, points, campaigns, mapped);
    }

    internal static async Task<IReadOnlyList<ClassScheduleDto>> MapSchedules(IGymDbContext db, IReadOnlyList<ClassSchedule> schedules, CancellationToken cancellationToken)
    {
        if (schedules.Count == 0)
            return Array.Empty<ClassScheduleDto>();
        var templateIds = schedules.Select(item => item.CourseTemplateId).Distinct().ToList();
        var templates = await db.CourseTemplates.AsNoTracking().Where(item => templateIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var coachIds = schedules.Where(item => item.CoachId != null).Select(item => item.CoachId!.Value).Distinct().ToList();
        var coaches = await ClassMaps.CoachNames(db, coachIds, cancellationToken);
        return schedules.Select(item => ClassMaps.Schedule(
            item,
            templates.GetValueOrDefault(item.CourseTemplateId, ""),
            item.CoachId is long coachId ? coaches.GetValueOrDefault(coachId) : null)).ToList();
    }
}

public sealed class GetMemberProfileHandler : IRequestHandler<GetMemberProfileQuery, MemberProfileDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    public GetMemberProfileHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<MemberProfileDto> Handle(GetMemberProfileQuery request, CancellationToken cancellationToken)
    {
        var member = await MemberScope.Require(_db, _tenant, cancellationToken);
        return MemberScope.Profile(member, _phones);
    }
}

public sealed class UpdateMemberProfileHandler : IRequestHandler<UpdateMemberProfileCommand, MemberProfileDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    public UpdateMemberProfileHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<MemberProfileDto> Handle(UpdateMemberProfileCommand request, CancellationToken cancellationToken)
    {
        var member = await MemberScope.Require(_db, _tenant, cancellationToken);
        member.Name = request.Name.Trim();
        member.Gender = request.Gender;
        member.AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return MemberScope.Profile(member, _phones);
    }
}

public sealed class BindMemberPhoneHandler : IRequestHandler<BindMemberPhoneCommand, MemberProfileDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    public BindMemberPhoneHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<MemberProfileDto> Handle(BindMemberPhoneCommand request, CancellationToken cancellationToken)
    {
        var member = await MemberScope.Require(_db, _tenant, cancellationToken);
        var phone = request.Phone.Trim();
        var hash = _phones.Hash(phone);
        var taken = await _db.Members.IgnoreQueryFilters().AnyAsync(
            item => item.TenantId == _tenant.TenantId && item.Id != member.Id && item.PhoneHash == hash && !item.IsDeleted,
            cancellationToken);
        if (taken)
            throw new BusinessException(ErrorCodes.DuplicatePhone, "手机号已存在");
        member.PhoneEnc = _phones.Encrypt(phone);
        member.PhoneHash = hash;
        await _db.SaveChangesAsync(cancellationToken);
        return MemberScope.Profile(member, _phones);
    }
}

public sealed class GetEntryCodeHandler : IRequestHandler<GetEntryCodeQuery, EntryCodeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly TimeProvider _time;
    public GetEntryCodeHandler(IGymDbContext db, ITenantContext tenant, ICacheService cache, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _time = time;
    }

    public async Task<EntryCodeDto> Handle(GetEntryCodeQuery request, CancellationToken cancellationToken)
    {
        await MemberScope.Require(_db, _tenant, cancellationToken);
        var code = EntryCodes.Create();
        var expireAt = _time.GetUtcNow().UtcDateTime.AddSeconds(30);
        await _cache.SetAsync(EntryCodes.CacheKey(_tenant.TenantId, code), _tenant.UserId, TimeSpan.FromSeconds(30), cancellationToken);
        return new EntryCodeDto(code, expireAt, 30);
    }
}

public sealed class ListMemberCardsHandlerProxy : IRequestHandler<ListMemberCardsForSelfQuery, IReadOnlyList<MemberCardDto>>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberCardsHandlerProxy(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberCardDto>> Handle(ListMemberCardsForSelfQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        _ = _db;
        return await _sender.Send(new ListMemberCardsQuery(_tenant.UserId, null, false), cancellationToken);
    }
}

public record ListMemberCardsForSelfQuery : IRequest<IReadOnlyList<MemberCardDto>>;

public sealed class ListMemberCardTypesHandler : IRequestHandler<ListMemberCardTypesQuery, IReadOnlyList<CardTypeDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberCardTypesHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<CardTypeDto>> Handle(ListMemberCardTypesQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var items = await _db.CardTypes.AsNoTracking()
            .Where(item => item.Status == Statuses.Active)
            .OrderBy(item => item.Price)
            .ToListAsync(cancellationToken);
        return items.Select(CardTypeMapper.ToDto).ToList();
    }
}

public sealed class ListMemberSchedulesHandler : IRequestHandler<ListMemberSchedulesQuery, IReadOnlyList<ClassScheduleDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public ListMemberSchedulesHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<IReadOnlyList<ClassScheduleDto>> Handle(ListMemberSchedulesQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var now = _time.GetUtcNow().UtcDateTime;
        var from = request.From ?? now;
        var to = request.To ?? now.AddDays(14);
        var rows = await _db.ClassSchedules.AsNoTracking()
            .Where(item => item.StartAt >= from && item.StartAt < to && item.Status == ClassRules.Scheduled)
            .OrderBy(item => item.StartAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        return await GetMemberHomeHandler.MapSchedules(_db, rows, cancellationToken);
    }
}

public sealed class MemberBookClassHandler : IRequestHandler<MemberBookClassCommand, ClassBookingDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public MemberBookClassHandler(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<ClassBookingDto> Handle(MemberBookClassCommand request, CancellationToken cancellationToken)
    {
        await MemberScope.Require(_db, _tenant, cancellationToken);
        return await _sender.Send(new BookClassCommand(request.ScheduleId, _tenant.UserId), cancellationToken);
    }
}

public sealed class MemberCancelBookingHandler : IRequestHandler<MemberCancelBookingCommand, ClassBookingDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public MemberCancelBookingHandler(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<ClassBookingDto> Handle(MemberCancelBookingCommand request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var owned = await _db.ClassBookings.AsNoTracking().AnyAsync(item => item.Id == request.Id && item.MemberId == _tenant.UserId, cancellationToken);
        if (!owned)
            throw new BusinessException(ErrorCodes.NotFound, "预约不存在");
        return await _sender.Send(new CancelClassBookingCommand(request.Id), cancellationToken);
    }
}

public sealed class ListMemberBookingsHandler : IRequestHandler<ListMemberBookingsQuery, IReadOnlyList<MemberBookingDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberBookingsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberBookingDto>> Handle(ListMemberBookingsQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await (
            from booking in _db.ClassBookings.AsNoTracking()
            join schedule in _db.ClassSchedules.AsNoTracking() on booking.ScheduleId equals schedule.Id
            join template in _db.CourseTemplates.AsNoTracking() on schedule.CourseTemplateId equals template.Id into templates
            from template in templates.DefaultIfEmpty()
            where booking.MemberId == _tenant.UserId
            orderby schedule.StartAt descending
            select new MemberBookingDto(booking.Id, schedule.Id, template != null ? template.Name : "", schedule.StartAt, schedule.EndAt, booking.Status))
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows;
    }
}

public sealed class ListMemberCoachesHandler : IRequestHandler<ListMemberCoachesQuery, IReadOnlyList<MemberCoachDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberCoachesHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberCoachDto>> Handle(ListMemberCoachesQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await (
            from employee in _db.Employees.AsNoTracking()
            join user in _db.Users.AsNoTracking() on employee.UserId equals user.Id
            where employee.Position != null && employee.Position.Contains("教练")
            orderby user.DisplayName
            select new MemberCoachDto(employee.Id, user.DisplayName ?? user.UserName, employee.Position)).ToListAsync(cancellationToken);
        return rows;
    }
}

public sealed class ListCoachSlotsHandler : IRequestHandler<ListCoachSlotsQuery, IReadOnlyList<CoachTimeSlotDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public ListCoachSlotsHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<IReadOnlyList<CoachTimeSlotDto>> Handle(ListCoachSlotsQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var coach = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.CoachId && item.Position != null && item.Position.Contains("教练"), cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "教练不存在");
        var windows = await _db.CoachSlots.AsNoTracking().Where(item => item.EmployeeId == coach.Id).ToListAsync(cancellationToken);
        var taken = await _db.PtLessons.AsNoTracking()
            .Where(item => item.CoachId == coach.Id && item.Status == ClassRules.Booked)
            .Select(item => item.StartAt)
            .ToListAsync(cancellationToken);
        var now = _time.GetUtcNow().UtcDateTime;
        var chinaToday = AppClock.ToChina(now).Date;
        var slots = new List<CoachTimeSlotDto>();
        for (var offset = 0; offset < 7 && slots.Count < 40; offset++)
        {
            var day = chinaToday.AddDays(offset);
            var weekday = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
            foreach (var window in windows.Where(item => item.Weekday == weekday))
            {
                if (!TimeOnly.TryParse(window.StartTime, out var startClock) || !TimeOnly.TryParse(window.EndTime, out var endClock))
                    continue;
                for (var cursor = startClock; cursor.AddHours(1) <= endClock && slots.Count < 40; cursor = cursor.AddHours(1))
                {
                    var start = AppClock.ChinaToUtc(day.Add(cursor.ToTimeSpan()));
                    if (start <= now || taken.Contains(start))
                        continue;
                    slots.Add(new CoachTimeSlotDto(start, start.AddHours(1)));
                }
            }
        }

        return slots;
    }
}

public sealed class MemberBookPtHandler : IRequestHandler<MemberBookPtCommand, PtLessonDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public MemberBookPtHandler(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<PtLessonDto> Handle(MemberBookPtCommand request, CancellationToken cancellationToken)
    {
        await MemberScope.Require(_db, _tenant, cancellationToken);
        if (!await _db.Employees.AnyAsync(item => item.Id == request.CoachId && item.Position != null && item.Position.Contains("教练"), cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "教练不存在");
        var packages = await _db.PtPackages.Where(item => item.MemberId == _tenant.UserId && item.RemainLessons > 0).ToListAsync(cancellationToken);
        var package = packages.FirstOrDefault(item => item.CoachId == request.CoachId) ?? packages.FirstOrDefault()
            ?? throw new BusinessException(ErrorCodes.Conflict, "没有可用的私教课包");
        return await _sender.Send(new BookPtLessonCommand(package.Id, request.CoachId, request.StartAt, request.Note), cancellationToken);
    }
}

public sealed class MemberConfirmPtHandler : IRequestHandler<MemberConfirmPtCommand, PtLessonDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    public MemberConfirmPtHandler(ISender sender, IGymDbContext db, ITenantContext tenant, ICacheService cache)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
        _cache = cache;
    }

    public async Task<PtLessonDto> Handle(MemberConfirmPtCommand request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var lesson = await _db.PtLessons.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.Id && item.MemberId == _tenant.UserId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课不存在");
        var key = PtConfirmCodes.Key(_tenant.TenantId, lesson.Id);
        var expected = await _cache.GetAsync<string>(key, cancellationToken);
        if (string.IsNullOrWhiteSpace(expected))
            throw new BusinessException(ErrorCodes.Conflict, "请让教练重新发起核销");
        if (!string.Equals(expected, request.Code.Trim(), StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.ValidationFailed, "确认码不正确");
        var result = await _sender.Send(new CompletePtLessonCommand(lesson.Id), cancellationToken);
        await _cache.RemoveAsync(key, cancellationToken);
        return result;
    }
}

public sealed class ListMemberBodyTestsHandler : IRequestHandler<ListMemberBodyTestsQuery, IReadOnlyList<BodyTestDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberBodyTestsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<BodyTestDto>> Handle(ListMemberBodyTestsQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await _db.BodyTests.AsNoTracking()
            .Where(item => item.MemberId == _tenant.UserId)
            .OrderByDescending(item => item.TestAt)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new BodyTestDto(item.Id, item.Height, item.Weight, item.BodyFat, item.MuscleMass, item.TestAt, Gym.Application.Members.BodyTestPhotos.Read(item.Photos))).ToList();
    }
}

public sealed class ListMemberCheckinsHandler : IRequestHandler<ListMemberCheckinsQuery, PagedResult<CheckinListItemDto>>
{
    private readonly ISender _sender;
    private readonly ITenantContext _tenant;
    public ListMemberCheckinsHandler(ISender sender, ITenantContext tenant)
    {
        _sender = sender;
        _tenant = tenant;
    }

    public async Task<PagedResult<CheckinListItemDto>> Handle(ListMemberCheckinsQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        return await _sender.Send(new ListCheckinsQuery(_tenant.UserId, request.Page, request.PageSize), cancellationToken);
    }
}

public record ListMemberCheckinsQuery(int Page, int PageSize) : IRequest<PagedResult<CheckinListItemDto>>;

public sealed class ListMemberCouponsHandler : IRequestHandler<ListMemberCouponsSelfQuery, IReadOnlyList<MemberCouponDto>>
{
    private readonly ISender _sender;
    private readonly ITenantContext _tenant;
    public ListMemberCouponsHandler(ISender sender, ITenantContext tenant)
    {
        _sender = sender;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberCouponDto>> Handle(ListMemberCouponsSelfQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        return await _sender.Send(new ListMemberCouponsQuery(_tenant.UserId, request.Status), cancellationToken);
    }
}

public record ListMemberCouponsSelfQuery(string? Status) : IRequest<IReadOnlyList<MemberCouponDto>>;

public sealed class GetMemberPointsHandler : IRequestHandler<GetMemberPointsQuery, MemberPointsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public GetMemberPointsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<MemberPointsDto> Handle(GetMemberPointsQuery request, CancellationToken cancellationToken)
    {
        var member = await MemberScope.Require(_db, _tenant, cancellationToken);
        var balance = await PointBook.Balance(_db, member.Id, cancellationToken);
        var rows = await _db.PointLedgers.AsNoTracking()
            .Where(item => item.MemberId == member.Id)
            .OrderByDescending(item => item.Id)
            .Take(20)
            .ToListAsync(cancellationToken);
        var items = rows.Select(item => new PointLedgerDto(item.Id, member.Id, member.Name, item.Change, item.Reason, item.Balance, item.CreatedAt)).ToList();
        return new MemberPointsDto(balance, items);
    }
}

public record GetMemberPointsQuery : IRequest<MemberPointsDto>;

public sealed class ListMemberOrdersHandler : IRequestHandler<ListMemberOrdersQuery, IReadOnlyList<MemberOrderDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberOrdersHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberOrderDto>> Handle(ListMemberOrdersQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await _db.Orders.AsNoTracking()
            .Where(item => item.MemberId == _tenant.UserId)
            .OrderByDescending(item => item.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);
        return rows.Select(MemberScope.Order).ToList();
    }
}

public sealed class MemberCreateOrderHandler : IRequestHandler<MemberCreateOrderCommand, MemberOrderDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public MemberCreateOrderHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberOrderDto> Handle(MemberCreateOrderCommand request, CancellationToken cancellationToken)
    {
        await MemberScope.Require(_db, _tenant, cancellationToken);
        var cardType = await _db.CardTypes.FirstOrDefaultAsync(item => item.Id == request.CardTypeId && item.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在");
        var now = _time.GetUtcNow().UtcDateTime;
        var order = new Order
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            OrderNo = OrderMaps.NewNumber(now),
            MemberId = _tenant.UserId,
            OrderType = "card",
            TotalAmount = cardType.Price,
            DiscountAmount = 0,
            PaidAmount = 0,
            Status = Statuses.Pending,
            CreatedBy = _tenant.UserId
        };
        order.Items.Add(new OrderItem
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ItemType = "card",
            ItemId = cardType.Id,
            Qty = 1,
            Price = cardType.Price,
            Amount = cardType.Price,
            CreatedBy = _tenant.UserId
        });
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);
        return MemberScope.Order(order);
    }
}

public sealed class MemberWxPayHandler : IRequestHandler<CreateMemberOrderQuery, WxPayParamsDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public MemberWxPayHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<WxPayParamsDto> Handle(CreateMemberOrderQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var order = await _db.Orders.FirstOrDefaultAsync(item => item.Id == request.Id && item.MemberId == _tenant.UserId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        if (order.Status == Statuses.Paid)
            throw new BusinessException(ErrorCodes.Conflict, "订单已支付");
        if (order.Status != Statuses.Pending)
            throw new BusinessException(ErrorCodes.Conflict, "订单当前不可支付");
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        _ = _time;
        return new WxPayParamsDto(
            "wx-stub",
            stamp,
            Guid.NewGuid().ToString("N"),
            $"prepay_id=stub-{order.Id}",
            "RSA",
            "stub");
    }
}

public sealed class ListMemberContractsHandler : IRequestHandler<ListMemberContractsQuery, IReadOnlyList<MemberContractDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListMemberContractsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<MemberContractDto>> Handle(ListMemberContractsQuery request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var rows = await _db.Contracts.AsNoTracking().Where(item => item.MemberId == _tenant.UserId).OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        var templateIds = rows.Where(item => item.TemplateId != null).Select(item => item.TemplateId!.Value).Distinct().ToList();
        var templates = await _db.ContractTemplates.AsNoTracking().Where(item => templateIds.Contains(item.Id)).ToListAsync(cancellationToken);
        return rows.Select(item =>
        {
            var template = templates.FirstOrDefault(row => row.Id == item.TemplateId);
            return new MemberContractDto(item.Id, template?.Name, null, item.FileUrl, item.SignedAt, item.Status);
        }).ToList();
    }
}

public sealed class MemberSignContractHandler : IRequestHandler<MemberSignContractCommand, MemberContractDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public MemberSignContractHandler(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<MemberContractDto> Handle(MemberSignContractCommand request, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(_tenant);
        var owned = await _db.Contracts.AsNoTracking().AnyAsync(item => item.Id == request.Id && item.MemberId == _tenant.UserId, cancellationToken);
        if (!owned)
            throw new BusinessException(ErrorCodes.NotFound, "合同不存在");
        var signed = await _sender.Send(new SignContractCommand(request.Id), cancellationToken);
        return new MemberContractDto(signed.Id, signed.TemplateName, signed.Content, signed.FileUrl, signed.SignedAt, signed.Status);
    }
}

internal static class MemberScope
{
    public static async Task<Member> Require(IGymDbContext db, ITenantContext tenant, CancellationToken cancellationToken)
    {
        ClientActors.RequireMember(tenant);
        return await db.Members.FirstOrDefaultAsync(item => item.Id == tenant.UserId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "未登录或令牌无效");
    }

    public static MemberProfileDto Profile(Member member, IPhoneProtector phones)
    {
        var phone = MemberAccounts.ReadPhone(member, phones);
        return new MemberProfileDto(member.Id, member.Name, phone, member.Gender, member.AvatarUrl, phone is null);
    }

    public static MemberOrderDto Order(Order order) => new(
        order.Id,
        order.OrderNo,
        order.OrderType,
        order.TotalAmount,
        order.DiscountAmount,
        order.PaidAmount,
        order.Status,
        order.CreatedAt);
}

public static class PtConfirmCodes
{
    public static string Key(long tenantId, long lessonId) => $"pt-confirm:{tenantId}:{lessonId}";
}
