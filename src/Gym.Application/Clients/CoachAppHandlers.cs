using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Cards;
using Gym.Application.Classes;
using Gym.Application.Common;
using Gym.Application.Finance;
using Gym.Application.Sales;
using Gym.Domain.Classes;
using Gym.Domain.Rules;
using Gym.Domain.Sales;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public record CoachSlotDto(int Weekday, string StartTime, string EndTime);

public record CoachSlotInput(int Weekday, string StartTime, string EndTime);

public record SaveCoachScheduleCommand(List<CoachSlotInput> Slots) : IRequest<IReadOnlyList<CoachSlotDto>>;

public record CoachTodayDto(IReadOnlyList<ClassScheduleDto> Classes, IReadOnlyList<PtLessonDto> Lessons);

public record CoachStudentDto(long Id, string Name, string? Phone, int RemainLessons);

public record TrainingRecordDto(long Id, long MemberId, long? PtLessonId, string Content, DateTime RecordedAt);

public record CoachStudentDetailDto(
    long Id,
    string Name,
    string? Phone,
    IReadOnlyList<PtPackageDto> Packages,
    IReadOnlyList<PtLessonDto> Lessons,
    IReadOnlyList<TrainingRecordDto> Records,
    IReadOnlyList<MemberCardDto> Cards);

public record PtConfirmCodeDto(long LessonId, string ConfirmCode, int ExpiresIn);

public record CreateTrainingRecordCommand(long MemberId, long? PtLessonId, string Content) : IRequest<TrainingRecordDto>;

public record CoachCommissionDto(long Id, string? SourceType, decimal Amount, string Month);

public record CoachPerformanceDto(string Month, int CompletedLessons, int ClassSessions, decimal CommissionAmount, IReadOnlyList<CoachCommissionDto> Items);

public record GetCoachTodayQuery : IRequest<CoachTodayDto>;

public record GetCoachScheduleQuery : IRequest<IReadOnlyList<CoachSlotDto>>;

public record ListCoachStudentsQuery : IRequest<IReadOnlyList<CoachStudentDto>>;

public record GetCoachStudentQuery(long Id) : IRequest<CoachStudentDetailDto>;

public record CoachStartPtCommand(long Id) : IRequest<PtConfirmCodeDto>;

public record GetCoachPerformanceQuery : IRequest<CoachPerformanceDto>;

public record ListCoachLeadsQuery : IRequest<IReadOnlyList<LeadDto>>;

public record CreateCoachLeadCommand(string Name, string? Phone, string? Source, DateTime? NextFollowAt) : IRequest<LeadDto>;

public record AddCoachLeadFollowUpCommand(long Id, string Content, string? Method, DateTime? NextFollowAt) : IRequest<LeadFollowUpDto>;

public sealed class SaveCoachScheduleCommandValidator : AbstractValidator<SaveCoachScheduleCommand>
{
    public SaveCoachScheduleCommandValidator()
    {
        RuleFor(x => x.Slots).NotNull().Must(slots => slots.Count <= 21).WithMessage("可约时段不能超过 21 条");
        RuleForEach(x => x.Slots).ChildRules(slot =>
        {
            slot.RuleFor(item => item.Weekday).InclusiveBetween(1, 7).WithMessage("星期取值应为 1 到 7");
            slot.RuleFor(item => item.StartTime).Matches(@"^([01]\d|2[0-3]):[0-5]\d$").WithMessage("开始时间格式应为 HH:mm");
            slot.RuleFor(item => item.EndTime).Matches(@"^([01]\d|2[0-3]):[0-5]\d$").WithMessage("结束时间格式应为 HH:mm");
        });
    }
}

public sealed class GetCoachStudentQueryValidator : AbstractValidator<GetCoachStudentQuery>
{
    public GetCoachStudentQueryValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class CoachStartPtCommandValidator : AbstractValidator<CoachStartPtCommand>
{
    public CoachStartPtCommandValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class CreateTrainingRecordCommandValidator : AbstractValidator<CreateTrainingRecordCommand>
{
    public CreateTrainingRecordCommandValidator()
    {
        RuleFor(x => x.MemberId).GreaterThan(0);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(500).WithMessage("训练内容不能为空");
    }
}

public sealed class CreateCoachLeadCommandValidator : AbstractValidator<CreateCoachLeadCommand>
{
    public CreateCoachLeadCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("姓名不能为空");
        RuleFor(x => x.Phone).Must(phone => string.IsNullOrWhiteSpace(phone) || Regex.IsMatch(phone, @"^1\d{10}$")).WithMessage("手机号格式不正确");
        RuleFor(x => x.Source).MaximumLength(30);
    }
}

public sealed class AddCoachLeadFollowUpCommandValidator : AbstractValidator<AddCoachLeadFollowUpCommand>
{
    public AddCoachLeadFollowUpCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(500).WithMessage("跟进内容不能为空");
        RuleFor(x => x.Method).MaximumLength(20);
    }
}

public sealed class GetCoachTodayHandler : IRequestHandler<GetCoachTodayQuery, CoachTodayDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public GetCoachTodayHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CoachTodayDto> Handle(GetCoachTodayQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var (start, end) = FinanceClock.DayRange(FinanceClock.ChinaToday(_time));
        var classes = await _db.ClassSchedules.AsNoTracking()
            .Where(item => item.CoachId == coach.Id && item.StartAt >= start && item.StartAt < end && item.Status != ClassRules.Cancelled)
            .OrderBy(item => item.StartAt)
            .ToListAsync(cancellationToken);
        var lessons = await _db.PtLessons.AsNoTracking()
            .Where(item => item.CoachId == coach.Id && item.StartAt >= start && item.StartAt < end)
            .OrderBy(item => item.StartAt)
            .ToListAsync(cancellationToken);
        var mappedLessons = new List<PtLessonDto>();
        foreach (var lesson in lessons)
            mappedLessons.Add(await ListPtLessonsHandler.MapOne(_db, lesson, cancellationToken));
        return new CoachTodayDto(await GetMemberHomeHandler.MapSchedules(_db, classes, cancellationToken), mappedLessons);
    }
}

public sealed class GetCoachScheduleHandler : IRequestHandler<GetCoachScheduleQuery, IReadOnlyList<CoachSlotDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public GetCoachScheduleHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<CoachSlotDto>> Handle(GetCoachScheduleQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var rows = await _db.CoachSlots.AsNoTracking()
            .Where(item => item.EmployeeId == coach.Id)
            .OrderBy(item => item.Weekday).ThenBy(item => item.StartTime)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new CoachSlotDto(item.Weekday, item.StartTime, item.EndTime)).ToList();
    }
}

public sealed class SaveCoachScheduleHandler : IRequestHandler<SaveCoachScheduleCommand, IReadOnlyList<CoachSlotDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public SaveCoachScheduleHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<CoachSlotDto>> Handle(SaveCoachScheduleCommand request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var parsed = request.Slots.Select(item => (
            item.Weekday,
            Start: TimeOnly.Parse(item.StartTime),
            End: TimeOnly.Parse(item.EndTime),
            item.StartTime,
            item.EndTime)).ToList();
        if (parsed.Any(item => item.Start >= item.End))
            throw new BusinessException(ErrorCodes.ValidationFailed, "结束时间必须晚于开始时间");
        foreach (var group in parsed.GroupBy(item => item.Weekday))
        {
            var ordered = group.OrderBy(item => item.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Start < ordered[i - 1].End)
                    throw new BusinessException(ErrorCodes.ValidationFailed, "同一天的时段不能重叠");
            }
        }

        var existing = await _db.CoachSlots.Where(item => item.EmployeeId == coach.Id).ToListAsync(cancellationToken);
        foreach (var row in existing)
            _db.CoachSlots.Remove(row);
        foreach (var item in parsed)
        {
            _db.CoachSlots.Add(new CoachSlot
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                EmployeeId = coach.Id,
                Weekday = item.Weekday,
                StartTime = item.StartTime,
                EndTime = item.EndTime,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return parsed
            .OrderBy(item => item.Weekday).ThenBy(item => item.StartTime)
            .Select(item => new CoachSlotDto(item.Weekday, item.StartTime, item.EndTime))
            .ToList();
    }
}

public sealed class ListCoachStudentsHandler : IRequestHandler<ListCoachStudentsQuery, IReadOnlyList<CoachStudentDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    public ListCoachStudentsHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<IReadOnlyList<CoachStudentDto>> Handle(ListCoachStudentsQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var ids = await CoachStudents.Ids(_db, coach.Id, cancellationToken);
        var members = await _db.Members.AsNoTracking().Where(item => ids.Contains(item.Id)).OrderBy(item => item.Name).ToListAsync(cancellationToken);
        var packageRows = ids.Count == 0
            ? new List<(long MemberId, int RemainLessons)>()
            : (await _db.PtPackages.AsNoTracking()
                .Where(item => ids.Contains(item.MemberId))
                .Select(item => new { item.MemberId, item.RemainLessons })
                .ToListAsync(cancellationToken))
                .Select(item => (item.MemberId, item.RemainLessons))
                .ToList();
        var remainMap = packageRows.GroupBy(item => item.MemberId).ToDictionary(group => group.Key, group => group.Sum(item => item.RemainLessons));
        return members.Select(item => new CoachStudentDto(
            item.Id,
            item.Name,
            MemberMapper.DisplayPhone(item, _tenant, _phones),
            remainMap.GetValueOrDefault(item.Id))).ToList();
    }
}

public sealed class GetCoachStudentHandler : IRequestHandler<GetCoachStudentQuery, CoachStudentDetailDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly ISender _sender;
    public GetCoachStudentHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, ISender sender)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _sender = sender;
    }

    public async Task<CoachStudentDetailDto> Handle(GetCoachStudentQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        if (!await CoachStudents.Related(_db, coach.Id, request.Id, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "学员不存在");
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "学员不存在");
        var packages = await _sender.Send(new ListPtPackagesQuery(member.Id), cancellationToken);
        var lessons = await _sender.Send(new ListPtLessonsQuery(member.Id, coach.Id, null), cancellationToken);
        var records = await _db.TrainingRecords.AsNoTracking()
            .Where(item => item.MemberId == member.Id && item.CoachId == coach.Id)
            .OrderByDescending(item => item.RecordedAt)
            .Select(item => new TrainingRecordDto(item.Id, item.MemberId, item.PtLessonId, item.Content, item.RecordedAt))
            .ToListAsync(cancellationToken);
        var cards = await _sender.Send(new ListMemberCardsQuery(member.Id, null, false), cancellationToken);
        return new CoachStudentDetailDto(member.Id, member.Name, MemberMapper.DisplayPhone(member, _tenant, _phones), packages, lessons, records, cards);
    }
}

public sealed class CoachStartPtHandler : IRequestHandler<CoachStartPtCommand, PtConfirmCodeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    public CoachStartPtHandler(IGymDbContext db, ITenantContext tenant, ICacheService cache)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
    }

    public async Task<PtConfirmCodeDto> Handle(CoachStartPtCommand request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var lesson = await _db.PtLessons.FirstOrDefaultAsync(item => item.Id == request.Id && item.CoachId == coach.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课不存在");
        if (lesson.Status != ClassRules.Booked)
            throw new BusinessException(ErrorCodes.Conflict, "只有已预约的私教课可以核销");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        await _cache.SetAsync(PtConfirmCodes.Key(_tenant.TenantId, lesson.Id), code, TimeSpan.FromMinutes(10), cancellationToken);
        return new PtConfirmCodeDto(lesson.Id, code, 600);
    }
}

public sealed class CreateTrainingRecordHandler : IRequestHandler<CreateTrainingRecordCommand, TrainingRecordDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public CreateTrainingRecordHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<TrainingRecordDto> Handle(CreateTrainingRecordCommand request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        if (!await CoachStudents.Related(_db, coach.Id, request.MemberId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "学员不存在");
        if (request.PtLessonId is long lessonId && !await _db.PtLessons.AnyAsync(item => item.Id == lessonId && item.MemberId == request.MemberId && item.CoachId == coach.Id, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "私教课不存在");
        var now = _time.GetUtcNow().UtcDateTime;
        var record = new TrainingRecord
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberId = request.MemberId,
            PtLessonId = request.PtLessonId,
            CoachId = coach.Id,
            Content = request.Content.Trim(),
            RecordedAt = now,
            CreatedBy = _tenant.UserId
        };
        _db.TrainingRecords.Add(record);
        await _db.SaveChangesAsync(cancellationToken);
        return new TrainingRecordDto(record.Id, record.MemberId, record.PtLessonId, record.Content, record.RecordedAt);
    }
}

public sealed class GetCoachPerformanceHandler : IRequestHandler<GetCoachPerformanceQuery, CoachPerformanceDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public GetCoachPerformanceHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CoachPerformanceDto> Handle(GetCoachPerformanceQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var today = FinanceClock.ChinaToday(_time);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var (start, end) = (FinanceClock.DayRange(monthStart).Start, FinanceClock.DayRange(monthStart.AddMonths(1)).Start);
        var month = $"{today:yyyy-MM}";
        var lessons = await _db.PtLessons.CountAsync(
            item => item.CoachId == coach.Id && item.Status == ClassRules.Completed && item.StartAt >= start && item.StartAt < end,
            cancellationToken);
        var sessions = await _db.ClassSchedules.CountAsync(
            item => item.CoachId == coach.Id && item.Status != ClassRules.Cancelled && item.StartAt >= start && item.StartAt < end,
            cancellationToken);
        var rows = await _db.Commissions.AsNoTracking()
            .Where(item => item.EmployeeId == coach.Id && item.Month == month)
            .ToListAsync(cancellationToken);
        var amount = rows.Sum(item => item.Amount);
        return new CoachPerformanceDto(
            month,
            lessons,
            sessions,
            amount,
            rows.Select(item => new CoachCommissionDto(item.Id, item.SourceType, item.Amount, item.Month)).ToList());
    }
}

public sealed class ListCoachLeadsHandler : IRequestHandler<ListCoachLeadsQuery, IReadOnlyList<LeadDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public ListCoachLeadsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<LeadDto>> Handle(ListCoachLeadsQuery request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var rows = await _db.Leads.AsNoTracking().Where(item => item.OwnerId == coach.Id).OrderByDescending(item => item.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, rows.Select(item => item.OwnerId), cancellationToken);
        return rows.Select(item => LeadMaps.ToDto(item, names, _tenant)).ToList();
    }
}

public sealed class CreateCoachLeadHandler : IRequestHandler<CreateCoachLeadCommand, LeadDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateCoachLeadHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadDto> Handle(CreateCoachLeadCommand request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        await LeadMaps.EnsurePhoneAvailable(_db, phone, null, cancellationToken);
        var lead = new Lead
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Phone = phone,
            Source = string.IsNullOrWhiteSpace(request.Source) ? null : request.Source.Trim(),
            OwnerId = coach.Id,
            Stage = LeadStages.Following,
            NextFollowAt = request.NextFollowAt,
            CreatedBy = _tenant.UserId
        };
        _db.Leads.Add(lead);
        await _db.SaveChangesAsync(cancellationToken);
        var names = await LeadMaps.OwnerNames(_db, [lead.OwnerId], cancellationToken);
        return LeadMaps.ToDto(lead, names, _tenant);
    }
}

public sealed class AddCoachLeadFollowUpHandler : IRequestHandler<AddCoachLeadFollowUpCommand, LeadFollowUpDto>
{
    private readonly ISender _sender;
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public AddCoachLeadFollowUpHandler(ISender sender, IGymDbContext db, ITenantContext tenant)
    {
        _sender = sender;
        _db = db;
        _tenant = tenant;
    }

    public async Task<LeadFollowUpDto> Handle(AddCoachLeadFollowUpCommand request, CancellationToken cancellationToken)
    {
        var coach = await ClientActors.RequireCoach(_db, _tenant, cancellationToken);
        var lead = await _db.Leads.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.Id && item.OwnerId == coach.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "线索不存在");
        return await _sender.Send(new AddLeadFollowUpCommand(lead.Id, request.Content, request.Method, request.NextFollowAt), cancellationToken);
    }
}

internal static class CoachStudents
{
    public static async Task<List<long>> Ids(IGymDbContext db, long employeeId, CancellationToken cancellationToken)
    {
        var owned = await db.Members.AsNoTracking().Where(item => item.OwnerCoachId == employeeId).Select(item => item.Id).ToListAsync(cancellationToken);
        var packaged = await db.PtPackages.AsNoTracking().Where(item => item.CoachId == employeeId).Select(item => item.MemberId).ToListAsync(cancellationToken);
        var taught = await db.PtLessons.AsNoTracking().Where(item => item.CoachId == employeeId).Select(item => item.MemberId).ToListAsync(cancellationToken);
        return owned.Concat(packaged).Concat(taught).Distinct().ToList();
    }

    public static async Task<bool> Related(IGymDbContext db, long employeeId, long memberId, CancellationToken cancellationToken)
    {
        if (await db.Members.AnyAsync(item => item.Id == memberId && item.OwnerCoachId == employeeId, cancellationToken))
            return true;
        if (await db.PtPackages.AnyAsync(item => item.MemberId == memberId && item.CoachId == employeeId, cancellationToken))
            return true;
        return await db.PtLessons.AnyAsync(item => item.MemberId == memberId && item.CoachId == employeeId, cancellationToken);
    }
}
