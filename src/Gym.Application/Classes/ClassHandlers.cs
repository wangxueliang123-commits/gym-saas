using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Cards;
using Gym.Domain.Classes;
using Gym.Domain.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Classes;

public record CourseTemplateDto(long Id, string Name, int Duration, int Capacity, string? Level, string? CoverUrl, DateTime CreatedAt);

public record CreateCourseTemplateCommand(string Name, int Duration, int Capacity, string? Level, string? CoverUrl) : IRequest<CourseTemplateDto>;

public record ListCourseTemplatesQuery : IRequest<IReadOnlyList<CourseTemplateDto>>;

public record ClassScheduleDto(
    long Id,
    long CourseTemplateId,
    string TemplateName,
    long? CoachId,
    string? CoachName,
    long? RoomId,
    DateTime StartAt,
    DateTime EndAt,
    int Capacity,
    int BookedCount,
    string Status);

public record CreateClassScheduleCommand(long CourseTemplateId, long? CoachId, long? RoomId, DateTime StartAt, int? Capacity) : IRequest<ClassScheduleDto>;

public record BatchClassScheduleCommand(
    long CourseTemplateId,
    long? CoachId,
    long? RoomId,
    DateTime From,
    DateTime To,
    int[] Weekdays,
    string Time,
    int? Capacity) : IRequest<IReadOnlyList<ClassScheduleDto>>;

public record UpdateClassScheduleCommand(long Id, long? CoachId, long? RoomId, DateTime StartAt, int Capacity) : IRequest<ClassScheduleDto>;

public record CancelClassScheduleCommand(long Id, string? Reason) : IRequest<ClassScheduleDto>;

public record ListClassSchedulesQuery(DateTime? From, DateTime? To, long? CoachId, long? RoomId) : IRequest<IReadOnlyList<ClassScheduleDto>>;

public record CoachOptionDto(long Id, string Name, string? Position);

public record ListCoachesQuery : IRequest<IReadOnlyList<CoachOptionDto>>;

public record ClassBookingDto(long Id, long ScheduleId, long MemberId, string MemberName, long? MemberCardId, string Status, DateTime BookedAt);

public record ScheduleBookingListDto(ClassScheduleDto Schedule, IReadOnlyList<ClassBookingDto> Items);

public record ListScheduleBookingsQuery(long ScheduleId) : IRequest<ScheduleBookingListDto>;

public record BookClassCommand(long ScheduleId, long MemberId) : IRequest<ClassBookingDto>;

public record CheckinClassBookingCommand(long Id) : IRequest<ClassBookingDto>;

public record CancelClassBookingCommand(long Id) : IRequest<ClassBookingDto>;

public sealed class CreateCourseTemplateCommandValidator : AbstractValidator<CreateCourseTemplateCommand>
{
    public CreateCourseTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("课程名称不能为空");
        RuleFor(x => x.Duration).GreaterThan(0).WithMessage("课程时长必须大于 0");
        RuleFor(x => x.Capacity).GreaterThan(0).WithMessage("课程容量必须大于 0");
        RuleFor(x => x.Level).MaximumLength(20);
        RuleFor(x => x.CoverUrl).MaximumLength(500);
    }
}

public sealed class CreateClassScheduleCommandValidator : AbstractValidator<CreateClassScheduleCommand>
{
    public CreateClassScheduleCommandValidator()
    {
        RuleFor(x => x.CourseTemplateId).GreaterThan(0);
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写开课时间");
        RuleFor(x => x.Capacity).Must(value => value is null or >= 0).WithMessage("容量不能为负");
    }
}

public sealed class BatchClassScheduleCommandValidator : AbstractValidator<BatchClassScheduleCommand>
{
    public BatchClassScheduleCommandValidator()
    {
        RuleFor(x => x.CourseTemplateId).GreaterThan(0);
        RuleFor(x => x.Time).Matches(@"^([01]\d|2[0-3]):[0-5]\d$").WithMessage("上课时间格式应为 HH:mm");
        RuleFor(x => x.Weekdays).Must(days => days is { Length: > 0 } && days.All(day => day is >= 1 and <= 7)).WithMessage("请选择有效的星期");
        RuleFor(x => x.From).Must((cmd, from) => from != default && cmd.To != default && from.Date <= cmd.To.Date && (cmd.To.Date - from.Date).TotalDays <= 92)
            .WithMessage("排课日期范围需在 92 天内");
        RuleFor(x => x.Capacity).Must(value => value is null or >= 0).WithMessage("容量不能为负");
    }
}

public sealed class UpdateClassScheduleCommandValidator : AbstractValidator<UpdateClassScheduleCommand>
{
    public UpdateClassScheduleCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写开课时间");
        RuleFor(x => x.Capacity).GreaterThanOrEqualTo(0).WithMessage("容量不能为负");
    }
}

public sealed class BookClassCommandValidator : AbstractValidator<BookClassCommand>
{
    public BookClassCommandValidator()
    {
        RuleFor(x => x.ScheduleId).GreaterThan(0);
        RuleFor(x => x.MemberId).GreaterThan(0);
    }
}

public sealed class ListCourseTemplatesHandler : IRequestHandler<ListCourseTemplatesQuery, IReadOnlyList<CourseTemplateDto>>
{
    private readonly IGymDbContext _db;
    public ListCourseTemplatesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CourseTemplateDto>> Handle(ListCourseTemplatesQuery request, CancellationToken cancellationToken)
    {
        var items = await _db.CourseTemplates.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return items.Select(ClassMaps.Template).ToList();
    }
}

public sealed class CreateCourseTemplateHandler : IRequestHandler<CreateCourseTemplateCommand, CourseTemplateDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateCourseTemplateHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CourseTemplateDto> Handle(CreateCourseTemplateCommand request, CancellationToken cancellationToken)
    {
        var entity = new CourseTemplate
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Duration = request.Duration,
            Capacity = request.Capacity,
            Level = string.IsNullOrWhiteSpace(request.Level) ? null : request.Level.Trim(),
            CoverUrl = string.IsNullOrWhiteSpace(request.CoverUrl) ? null : request.CoverUrl.Trim(),
            CreatedBy = _tenant.UserId
        };
        _db.CourseTemplates.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return ClassMaps.Template(entity);
    }
}

public sealed class ListCoachesHandler : IRequestHandler<ListCoachesQuery, IReadOnlyList<CoachOptionDto>>
{
    private readonly IGymDbContext _db;
    public ListCoachesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CoachOptionDto>> Handle(ListCoachesQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from employee in _db.Employees.AsNoTracking()
            join user in _db.Users.AsNoTracking() on employee.UserId equals user.Id
            orderby user.DisplayName, user.UserName
            select new { employee.Id, user.DisplayName, user.UserName, employee.Position }).ToListAsync(cancellationToken);
        return rows.Select(row => new CoachOptionDto(row.Id, ClassMaps.PersonName(row.DisplayName, row.UserName), row.Position)).ToList();
    }
}

public sealed class ListClassSchedulesHandler : IRequestHandler<ListClassSchedulesQuery, IReadOnlyList<ClassScheduleDto>>
{
    private readonly IGymDbContext _db;
    public ListClassSchedulesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ClassScheduleDto>> Handle(ListClassSchedulesQuery request, CancellationToken cancellationToken)
    {
        var query = _db.ClassSchedules.AsNoTracking().AsQueryable();
        if (request.From is DateTime from)
            query = query.Where(item => item.StartAt >= from);
        if (request.To is DateTime to)
        {
            var end = to.TimeOfDay == TimeSpan.Zero ? to.Date.AddDays(1) : to;
            query = query.Where(item => item.StartAt < end);
        }
        if (request.CoachId is not null)
            query = query.Where(item => item.CoachId == request.CoachId);
        if (request.RoomId is not null)
            query = query.Where(item => item.RoomId == request.RoomId);

        var rows = await (
            from schedule in query
            join template in _db.CourseTemplates.AsNoTracking() on schedule.CourseTemplateId equals template.Id into templates
            from template in templates.DefaultIfEmpty()
            orderby schedule.StartAt
            select new
            {
                Schedule = schedule,
                TemplateName = template == null ? null : template.Name
            }).Take(500).ToListAsync(cancellationToken);
        var coaches = await ClassMaps.CoachNames(
            _db,
            rows.Where(item => item.Schedule.CoachId != null).Select(item => item.Schedule.CoachId!.Value).Distinct().ToList(),
            cancellationToken);
        return rows.Select(item => ClassMaps.Schedule(item.Schedule, item.TemplateName, item.Schedule.CoachId is long coachId ? coaches.GetValueOrDefault(coachId) : null)).ToList();
    }
}

public sealed class CreateClassScheduleHandler : IRequestHandler<CreateClassScheduleCommand, ClassScheduleDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CreateClassScheduleHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ClassScheduleDto> Handle(CreateClassScheduleCommand request, CancellationToken cancellationToken)
    {
        var template = await ClassSeatService.RequireTemplate(_db, request.CourseTemplateId, cancellationToken);
        await ClassSeatService.EnsureCoach(_db, request.CoachId, cancellationToken);
        var start = ClassMaps.AsUtc(request.StartAt);
        if (start <= _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.Conflict, "开课时间必须晚于当前时间");

        var schedule = new ClassSchedule
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            CourseTemplateId = template.Id,
            CoachId = ClassMaps.NullIfZero(request.CoachId),
            RoomId = ClassMaps.NullIfZero(request.RoomId),
            StartAt = start,
            EndAt = start.AddMinutes(template.Duration),
            Capacity = request.Capacity ?? template.Capacity,
            BookedCount = 0,
            Status = ClassRules.Scheduled,
            CreatedBy = _tenant.UserId
        };
        _db.ClassSchedules.Add(schedule);
        await _db.SaveChangesAsync(cancellationToken);
        return await ClassMaps.One(_db, schedule, cancellationToken);
    }
}

public sealed class BatchClassScheduleHandler : IRequestHandler<BatchClassScheduleCommand, IReadOnlyList<ClassScheduleDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public BatchClassScheduleHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<IReadOnlyList<ClassScheduleDto>> Handle(BatchClassScheduleCommand request, CancellationToken cancellationToken)
    {
        var template = await ClassSeatService.RequireTemplate(_db, request.CourseTemplateId, cancellationToken);
        await ClassSeatService.EnsureCoach(_db, request.CoachId, cancellationToken);
        var clock = TimeOnly.Parse(request.Time);
        var now = _time.GetUtcNow().UtcDateTime;
        var created = new List<ClassSchedule>();
        for (var day = DateOnly.FromDateTime(request.From.Date); day <= DateOnly.FromDateTime(request.To.Date); day = day.AddDays(1))
        {
            var weekday = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
            if (!request.Weekdays.Contains(weekday))
                continue;
            var start = AppClock.ChinaToUtc(day.ToDateTime(clock));
            if (start <= now)
                continue;
            created.Add(new ClassSchedule
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                CourseTemplateId = template.Id,
                CoachId = ClassMaps.NullIfZero(request.CoachId),
                RoomId = ClassMaps.NullIfZero(request.RoomId),
                StartAt = start,
                EndAt = start.AddMinutes(template.Duration),
                Capacity = request.Capacity ?? template.Capacity,
                BookedCount = 0,
                Status = ClassRules.Scheduled,
                CreatedBy = _tenant.UserId
            });
        }

        if (created.Count == 0)
            throw new BusinessException(ErrorCodes.Conflict, "没有可生成的排课");
        _db.ClassSchedules.AddRange(created);
        await _db.SaveChangesAsync(cancellationToken);
        return await ClassMaps.Many(_db, created, cancellationToken);
    }
}

public sealed class UpdateClassScheduleHandler : IRequestHandler<UpdateClassScheduleCommand, ClassScheduleDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public UpdateClassScheduleHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<ClassScheduleDto> Handle(UpdateClassScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await ClassSeatService.RequireSchedule(_db, request.Id, cancellationToken);
        if (schedule.Status != ClassRules.Scheduled)
            throw new BusinessException(ErrorCodes.Conflict, "课程已取消");
        var template = await ClassSeatService.RequireTemplate(_db, schedule.CourseTemplateId, cancellationToken);
        await ClassSeatService.EnsureCoach(_db, request.CoachId, cancellationToken);
        var start = ClassMaps.AsUtc(request.StartAt);
        if (start <= _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.Conflict, "开课时间必须晚于当前时间");
        var occupied = await _db.ClassBookings.CountAsync(
            item => item.ScheduleId == schedule.Id && (item.Status == ClassRules.Booked || item.Status == ClassRules.CheckedIn),
            cancellationToken);
        if (request.Capacity < occupied)
            throw new BusinessException(ErrorCodes.Conflict, "容量不能小于已预约人数");

        schedule.CoachId = ClassMaps.NullIfZero(request.CoachId);
        schedule.RoomId = ClassMaps.NullIfZero(request.RoomId);
        schedule.StartAt = start;
        schedule.EndAt = start.AddMinutes(template.Duration);
        schedule.Capacity = request.Capacity;
        await _db.SaveChangesAsync(cancellationToken);
        return await ClassMaps.One(_db, schedule, cancellationToken);
    }
}

public sealed class CancelClassScheduleHandler : IRequestHandler<CancelClassScheduleCommand, ClassScheduleDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CancelClassScheduleHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ClassScheduleDto> Handle(CancelClassScheduleCommand request, CancellationToken cancellationToken)
    {
        var seats = new ClassSeatService(_db, _tenant, _time);
        var schedule = await seats.CancelSchedule(request.Id, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await ClassMaps.One(_db, schedule, cancellationToken);
    }
}

public sealed class ListScheduleBookingsHandler : IRequestHandler<ListScheduleBookingsQuery, ScheduleBookingListDto>
{
    private readonly IGymDbContext _db;
    public ListScheduleBookingsHandler(IGymDbContext db) => _db = db;

    public async Task<ScheduleBookingListDto> Handle(ListScheduleBookingsQuery request, CancellationToken cancellationToken)
    {
        var schedule = await _db.ClassSchedules.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.ScheduleId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "排课不存在");
        var bookings = await _db.ClassBookings.AsNoTracking()
            .Where(item => item.ScheduleId == schedule.Id)
            .OrderBy(item => item.BookedAt)
            .ToListAsync(cancellationToken);
        var memberNames = await ClassMaps.MemberNames(_db, bookings.Select(item => item.MemberId), cancellationToken);
        var items = bookings.Select(item => ClassMaps.Booking(item, memberNames)).ToList();
        return new ScheduleBookingListDto(await ClassMaps.One(_db, schedule, cancellationToken), items);
    }
}

public sealed class BookClassHandler : IRequestHandler<BookClassCommand, ClassBookingDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public BookClassHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ClassBookingDto> Handle(BookClassCommand request, CancellationToken cancellationToken)
    {
        var seats = new ClassSeatService(_db, _tenant, _time);
        var booking = await seats.Book(request.ScheduleId, request.MemberId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var names = await ClassMaps.MemberNames(_db, [booking.MemberId], cancellationToken);
        return ClassMaps.Booking(booking, names);
    }
}

public sealed class CheckinClassBookingHandler : IRequestHandler<CheckinClassBookingCommand, ClassBookingDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CheckinClassBookingHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ClassBookingDto> Handle(CheckinClassBookingCommand request, CancellationToken cancellationToken)
    {
        var seats = new ClassSeatService(_db, _tenant, _time);
        var booking = await seats.Checkin(request.Id, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var names = await ClassMaps.MemberNames(_db, [booking.MemberId], cancellationToken);
        return ClassMaps.Booking(booking, names);
    }
}

public sealed class CancelClassBookingHandler : IRequestHandler<CancelClassBookingCommand, ClassBookingDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CancelClassBookingHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ClassBookingDto> Handle(CancelClassBookingCommand request, CancellationToken cancellationToken)
    {
        var seats = new ClassSeatService(_db, _tenant, _time);
        var booking = await seats.CancelBooking(request.Id, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var names = await ClassMaps.MemberNames(_db, [booking.MemberId], cancellationToken);
        return ClassMaps.Booking(booking, names);
    }
}

internal sealed class ClassSeatService
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public ClassSeatService(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private async Task<StoreRuleSet> Rules(CancellationToken cancellationToken)
    {
        var json = await _db.Stores.AsNoTracking().Where(item => item.Id == _tenant.StoreId).Select(item => item.Rules).FirstOrDefaultAsync(cancellationToken);
        return StoreRuleSet.Parse(json);
    }

    public async Task<ClassBooking> Book(long scheduleId, long memberId, CancellationToken cancellationToken)
    {
        var schedule = await RequireSchedule(_db, scheduleId, cancellationToken);
        var now = Now;
        if (schedule.Status != ClassRules.Scheduled || schedule.StartAt <= now)
            throw new BusinessException(ErrorCodes.Conflict, "课程已取消或已开始");

        var member = await _db.Members.FirstOrDefaultAsync(item => item.Id == memberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        if (member.Status is Statuses.Blacklist or Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "会员状态不可预约");

        var bookings = await _db.ClassBookings.Where(item => item.ScheduleId == schedule.Id).ToListAsync(cancellationToken);
        if (bookings.Any(item => item.MemberId == member.Id && ClassRules.BlocksDuplicate(item.Status)))
            throw new BusinessException(ErrorCodes.Conflict, "已预约该课程");

        var occupied = bookings.Count(item => ClassRules.OccupiesSeat(item.Status));
        var decision = ClassRules.NextBookingStatus(schedule.Capacity, occupied);
        var booking = new ClassBooking
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ScheduleId = schedule.Id,
            MemberId = member.Id,
            BookedAt = now,
            CreatedBy = _tenant.UserId
        };
        if (decision == ClassRules.Waitlist)
        {
            var card = await SelectClassCard(member.Id, now, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.InsufficientTimes, "没有可用于团课的会员卡");
            booking.Status = ClassRules.Waitlist;
            booking.MemberCardId = card.Card.Id;
        }
        else if (!await TakeSeat(booking, now, cancellationToken))
        {
            throw new BusinessException(ErrorCodes.InsufficientTimes, "没有可用于团课的会员卡");
        }

        _db.ClassBookings.Add(booking);
        bookings.Add(booking);
        schedule.BookedCount = bookings.Count(item => ClassRules.OccupiesSeat(item.Status));
        return booking;
    }

    public async Task<ClassBooking> CancelBooking(long bookingId, CancellationToken cancellationToken)
    {
        var booking = await _db.ClassBookings.FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "预约不存在");
        if (booking.Status is ClassRules.Cancelled or ClassRules.NoShow)
            throw new BusinessException(ErrorCodes.Conflict, "预约已结束");
        if (booking.Status == ClassRules.CheckedIn)
            throw new BusinessException(ErrorCodes.Conflict, "已签到的预约不能取消");

        var schedule = await RequireSchedule(_db, booking.ScheduleId, cancellationToken);
        var bookings = await _db.ClassBookings.Where(item => item.ScheduleId == schedule.Id).ToListAsync(cancellationToken);
        if (booking.Status == ClassRules.Waitlist)
        {
            booking.Status = ClassRules.Cancelled;
        }
        else if (ClassRules.IsLateCancel(schedule.StartAt, Now, (await Rules(cancellationToken)).CancelLeadHours))
        {
            booking.Status = ClassRules.NoShow;
            await Recognize(booking, "noshow", cancellationToken);
        }
        else
        {
            await RestoreTimes(booking, cancellationToken);
            booking.Status = ClassRules.Cancelled;
            await Promote(schedule, bookings, cancellationToken);
        }

        schedule.BookedCount = bookings.Count(item => ClassRules.OccupiesSeat(item.Status));
        return booking;
    }

    public async Task<ClassBooking> Checkin(long bookingId, CancellationToken cancellationToken)
    {
        var booking = await _db.ClassBookings.FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "预约不存在");
        if (booking.Status != ClassRules.Booked)
            throw new BusinessException(ErrorCodes.Conflict, "只有已预约的会员可以签到");
        var schedule = await RequireSchedule(_db, booking.ScheduleId, cancellationToken);
        if (schedule.Status != ClassRules.Scheduled)
            throw new BusinessException(ErrorCodes.Conflict, "课程已取消");
        if (!ClassRules.CanCheckin(schedule.StartAt, schedule.EndAt, Now, (await Rules(cancellationToken)).CheckinLeadMinutes))
            throw new BusinessException(ErrorCodes.Conflict, "不在上课签到时间");

        booking.Status = ClassRules.CheckedIn;
        await Recognize(booking, "class", cancellationToken);
        var bookings = await _db.ClassBookings.Where(item => item.ScheduleId == schedule.Id).ToListAsync(cancellationToken);
        schedule.BookedCount = bookings.Count(item => ClassRules.OccupiesSeat(item.Status));
        return booking;
    }

    public async Task<ClassSchedule> CancelSchedule(long scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await RequireSchedule(_db, scheduleId, cancellationToken);
        if (schedule.Status == ClassRules.Cancelled)
            throw new BusinessException(ErrorCodes.Conflict, "课程已取消");
        var bookings = await _db.ClassBookings.Where(item => item.ScheduleId == schedule.Id).ToListAsync(cancellationToken);
        foreach (var booking in bookings)
        {
            if (booking.Status == ClassRules.Waitlist)
                booking.Status = ClassRules.Cancelled;
            else if (booking.Status == ClassRules.Booked)
            {
                await RestoreTimes(booking, cancellationToken);
                booking.Status = ClassRules.Cancelled;
            }
        }

        schedule.Status = ClassRules.Cancelled;
        schedule.BookedCount = bookings.Count(item => ClassRules.OccupiesSeat(item.Status));
        return schedule;
    }

    private async Task Promote(ClassSchedule schedule, List<ClassBooking> bookings, CancellationToken cancellationToken)
    {
        var now = Now;
        while (bookings.Count(item => ClassRules.OccupiesSeat(item.Status)) < schedule.Capacity)
        {
            var next = bookings
                .Where(item => item.Status == ClassRules.Waitlist)
                .OrderBy(item => item.BookedAt)
                .ThenBy(item => item.Id)
                .FirstOrDefault();
            if (next is null)
                break;
            if (!await TakeSeat(next, now, cancellationToken))
                next.Status = ClassRules.Cancelled;
        }
    }

    private async Task<bool> TakeSeat(ClassBooking booking, DateTime now, CancellationToken cancellationToken)
    {
        (MemberCard Card, CardType Type)? picked = null;
        if (booking.MemberCardId is long cardId)
        {
            var held = await LoadCard(cardId, cancellationToken);
            if (held is not null && Usable(held.Value.Card, held.Value.Type, now))
                picked = held;
        }

        picked ??= await SelectClassCard(booking.MemberId, now, cancellationToken);
        if (picked is null)
            return false;
        if (picked.Value.Type.Kind == CardKinds.Times)
            DeductTimes(picked.Value.Card);
        booking.MemberCardId = picked.Value.Card.Id;
        booking.Status = ClassRules.Booked;
        return true;
    }

    private async Task<(MemberCard Card, CardType Type)?> SelectClassCard(long memberId, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await (
            from card in _db.MemberCards
            join type in _db.CardTypes on card.CardTypeId equals type.Id
            where card.MemberId == memberId
            orderby card.CreatedAt descending
            select new { card, type }).ToListAsync(cancellationToken);

        var period = rows.FirstOrDefault(item => item.type.Kind == CardKinds.Period && Usable(item.card, item.type, now));
        if (period is not null)
            return (period.card, period.type);
        var times = rows.FirstOrDefault(item => item.type.Kind == CardKinds.Times && Usable(item.card, item.type, now));
        if (times is not null)
            return (times.card, times.type);
        return null;
    }

    private async Task<(MemberCard Card, CardType Type)?> LoadCard(long cardId, CancellationToken cancellationToken)
    {
        var card = await _db.MemberCards.FirstOrDefaultAsync(item => item.Id == cardId, cancellationToken);
        if (card is null)
            return null;
        var type = await _db.CardTypes.FirstOrDefaultAsync(item => item.Id == card.CardTypeId, cancellationToken);
        return type is null ? null : (card, type);
    }

    private static bool Usable(MemberCard card, CardType type, DateTime now)
    {
        if (card.Status != Statuses.Active)
            return false;
        if (card.EndAt is not null && card.EndAt < now)
            return false;
        return type.Kind switch
        {
            CardKinds.Period => true,
            CardKinds.Times => (card.RemainTimes ?? 0) > 0,
            _ => false
        };
    }

    private static void DeductTimes(MemberCard card)
    {
        if ((card.RemainTimes ?? 0) <= 0)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");
        card.RemainTimes -= 1;
        if (card.RemainTimes <= 0)
        {
            card.RemainTimes = 0;
            card.Status = Statuses.Depleted;
        }
    }

    private async Task RestoreTimes(ClassBooking booking, CancellationToken cancellationToken)
    {
        if (booking.MemberCardId is not long cardId)
            return;
        var held = await LoadCard(cardId, cancellationToken);
        if (held is null || held.Value.Type.Kind != CardKinds.Times || held.Value.Card.Status == Statuses.Refunded)
            return;
        var card = held.Value.Card;
        card.RemainTimes = (card.RemainTimes ?? 0) + 1;
        if (card.Status == Statuses.Depleted)
            card.Status = Statuses.Active;
    }

    private async Task Recognize(ClassBooking booking, string sourceType, CancellationToken cancellationToken)
    {
        if (booking.MemberCardId is not long cardId)
            return;
        var held = await LoadCard(cardId, cancellationToken);
        if (held is null || held.Value.Type.Kind != CardKinds.Times)
            return;
        _db.RevenueRecognitions.Add(new RevenueRecognition
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberCardId = held.Value.Card.Id,
            SourceType = sourceType,
            Amount = ClassRules.UnitAmount(held.Value.Type.Price, held.Value.Type.Times),
            RecognizedAt = Now,
            CreatedBy = _tenant.UserId
        });
    }

    public static async Task<CourseTemplate> RequireTemplate(IGymDbContext db, long id, CancellationToken cancellationToken) =>
        await db.CourseTemplates.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "课程模板不存在");

    public static async Task<ClassSchedule> RequireSchedule(IGymDbContext db, long id, CancellationToken cancellationToken) =>
        await db.ClassSchedules.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "排课不存在");

    public static async Task EnsureCoach(IGymDbContext db, long? coachId, CancellationToken cancellationToken)
    {
        if (coachId is null or 0)
            return;
        if (!await db.Employees.AnyAsync(item => item.Id == coachId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "教练不存在");
    }
}

internal static class ClassMaps
{
    public static CourseTemplateDto Template(CourseTemplate entity) =>
        new(entity.Id, entity.Name, entity.Duration, entity.Capacity, entity.Level, entity.CoverUrl, entity.CreatedAt);

    public static string PersonName(string? displayName, string userName) =>
        string.IsNullOrWhiteSpace(displayName) ? userName : displayName;

    public static long? NullIfZero(long? value) => value is null or 0 ? null : value;

    public static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static async Task<ClassScheduleDto> One(IGymDbContext db, ClassSchedule schedule, CancellationToken cancellationToken)
    {
        var mapped = await Many(db, [schedule], cancellationToken);
        return mapped[0];
    }

    public static async Task<IReadOnlyList<ClassScheduleDto>> Many(IGymDbContext db, IReadOnlyCollection<ClassSchedule> schedules, CancellationToken cancellationToken)
    {
        var templateIds = schedules.Select(item => item.CourseTemplateId).Distinct().ToList();
        var templates = await db.CourseTemplates.AsNoTracking()
            .Where(item => templateIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Name })
            .ToListAsync(cancellationToken);
        var templateNames = templates.ToDictionary(item => item.Id, item => item.Name);
        var coachIds = schedules.Where(item => item.CoachId != null).Select(item => item.CoachId!.Value).Distinct().ToList();
        var coaches = await CoachNames(db, coachIds, cancellationToken);
        return schedules.Select(item => Schedule(
            item,
            templateNames.GetValueOrDefault(item.CourseTemplateId),
            item.CoachId is long coachId ? coaches.GetValueOrDefault(coachId) : null)).ToList();
    }

    public static async Task<Dictionary<long, string>> CoachNames(IGymDbContext db, IReadOnlyCollection<long> coachIds, CancellationToken cancellationToken)
    {
        if (coachIds.Count == 0)
            return new Dictionary<long, string>();
        var rows = await (
            from employee in db.Employees.AsNoTracking()
            join user in db.Users.AsNoTracking() on employee.UserId equals user.Id
            where coachIds.Contains(employee.Id)
            select new { employee.Id, user.DisplayName, user.UserName }).ToListAsync(cancellationToken);
        return rows.ToDictionary(item => item.Id, item => PersonName(item.DisplayName, item.UserName));
    }

    public static async Task<Dictionary<long, string>> MemberNames(IGymDbContext db, IEnumerable<long> memberIds, CancellationToken cancellationToken)
    {
        var ids = memberIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, string>();
        return await db.Members.AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    public static ClassScheduleDto Schedule(ClassSchedule entity, string? templateName, string? coachName) => new(
        entity.Id,
        entity.CourseTemplateId,
        string.IsNullOrWhiteSpace(templateName) ? "团课" : templateName,
        entity.CoachId,
        string.IsNullOrWhiteSpace(coachName) ? null : coachName,
        entity.RoomId,
        AsUtc(entity.StartAt),
        AsUtc(entity.EndAt),
        entity.Capacity,
        entity.BookedCount,
        entity.Status);

    public static ClassBookingDto Booking(ClassBooking entity, IReadOnlyDictionary<long, string> memberNames) => new(
        entity.Id,
        entity.ScheduleId,
        entity.MemberId,
        memberNames.GetValueOrDefault(entity.MemberId, ""),
        entity.MemberCardId,
        entity.Status,
        entity.BookedAt);
}
