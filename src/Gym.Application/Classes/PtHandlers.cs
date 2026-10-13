using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Classes;
using Gym.Domain.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Classes;

public record PtPackageDto(
    long Id,
    long MemberId,
    string MemberName,
    long? CoachId,
    string? CoachName,
    long? MemberCardId,
    int TotalLessons,
    int RemainLessons,
    int Consumed);

public record PtLessonDto(
    long Id,
    long PtPackageId,
    long MemberId,
    string MemberName,
    long CoachId,
    string CoachName,
    DateTime StartAt,
    string Status,
    DateTime? ConfirmedByMemberAt,
    string? Note);

public record ListPtPackagesQuery(long? MemberId) : IRequest<IReadOnlyList<PtPackageDto>>;

public record ListPtLessonsQuery(long? MemberId, long? CoachId, string? Status) : IRequest<IReadOnlyList<PtLessonDto>>;

public record BookPtLessonCommand(long PtPackageId, long CoachId, DateTime StartAt, string? Note) : IRequest<PtLessonDto>;

public record CompletePtLessonCommand(long Id) : IRequest<PtLessonDto>;

public record CancelPtLessonCommand(long Id) : IRequest<PtLessonDto>;

public sealed class BookPtLessonCommandValidator : AbstractValidator<BookPtLessonCommand>
{
    public BookPtLessonCommandValidator()
    {
        RuleFor(x => x.PtPackageId).GreaterThan(0);
        RuleFor(x => x.CoachId).GreaterThan(0).WithMessage("请选择教练");
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写上课时间");
        RuleFor(x => x.Note).MaximumLength(200);
    }
}

public sealed class ListPtPackagesHandler : IRequestHandler<ListPtPackagesQuery, IReadOnlyList<PtPackageDto>>
{
    private readonly IGymDbContext _db;
    public ListPtPackagesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PtPackageDto>> Handle(ListPtPackagesQuery request, CancellationToken cancellationToken)
    {
        var query = _db.PtPackages.AsNoTracking().AsQueryable();
        if (request.MemberId is not null)
            query = query.Where(item => item.MemberId == request.MemberId);
        var packages = await query.OrderByDescending(item => item.CreatedAt).Take(500).ToListAsync(cancellationToken);
        var members = await ClassMaps.MemberNames(_db, packages.Select(item => item.MemberId), cancellationToken);
        var coaches = await ClassMaps.CoachNames(_db, packages.Where(item => item.CoachId != null).Select(item => item.CoachId!.Value).Distinct().ToList(), cancellationToken);
        return packages.Select(item => new PtPackageDto(
            item.Id,
            item.MemberId,
            members.GetValueOrDefault(item.MemberId, ""),
            item.CoachId,
            item.CoachId is long coachId ? coaches.GetValueOrDefault(coachId) : null,
            item.MemberCardId,
            item.TotalLessons,
            item.RemainLessons,
            item.TotalLessons - item.RemainLessons)).ToList();
    }
}

public sealed class ListPtLessonsHandler : IRequestHandler<ListPtLessonsQuery, IReadOnlyList<PtLessonDto>>
{
    private readonly IGymDbContext _db;
    public ListPtLessonsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PtLessonDto>> Handle(ListPtLessonsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.PtLessons.AsNoTracking().AsQueryable();
        if (request.MemberId is not null)
            query = query.Where(item => item.MemberId == request.MemberId);
        if (request.CoachId is not null)
            query = query.Where(item => item.CoachId == request.CoachId);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        var lessons = await query.OrderByDescending(item => item.StartAt).Take(500).ToListAsync(cancellationToken);
        return await MapLessons(_db, lessons, cancellationToken);
    }

    internal static async Task<PtLessonDto> MapOne(IGymDbContext db, PtLesson lesson, CancellationToken cancellationToken)
    {
        var items = await MapLessons(db, [lesson], cancellationToken);
        return items[0];
    }

    private static async Task<IReadOnlyList<PtLessonDto>> MapLessons(IGymDbContext db, IReadOnlyCollection<PtLesson> lessons, CancellationToken cancellationToken)
    {
        var members = await ClassMaps.MemberNames(db, lessons.Select(item => item.MemberId), cancellationToken);
        var coaches = await ClassMaps.CoachNames(db, lessons.Select(item => item.CoachId).Distinct().ToList(), cancellationToken);
        return lessons.Select(item => new PtLessonDto(
            item.Id,
            item.PtPackageId,
            item.MemberId,
            members.GetValueOrDefault(item.MemberId, ""),
            item.CoachId,
            coaches.GetValueOrDefault(item.CoachId, ""),
            item.StartAt,
            item.Status,
            item.ConfirmedByMemberAt,
            item.Note)).ToList();
    }
}

public sealed class BookPtLessonHandler : IRequestHandler<BookPtLessonCommand, PtLessonDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public BookPtLessonHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<PtLessonDto> Handle(BookPtLessonCommand request, CancellationToken cancellationToken)
    {
        var package = await _db.PtPackages.FirstOrDefaultAsync(item => item.Id == request.PtPackageId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课包不存在");
        if (package.RemainLessons <= 0)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "私教课时不足");
        if (!await _db.Employees.AnyAsync(item => item.Id == request.CoachId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "教练不存在");

        var start = ClassMaps.AsUtc(request.StartAt);
        var now = _time.GetUtcNow().UtcDateTime;
        if (start <= now)
            throw new BusinessException(ErrorCodes.Conflict, "上课时间必须晚于当前时间");
        var overlap = await _db.PtLessons.AnyAsync(
            item => item.CoachId == request.CoachId && item.StartAt == start && item.Status == ClassRules.Booked,
            cancellationToken);
        if (overlap)
            throw new BusinessException(ErrorCodes.Conflict, "该教练在同一时间已有私教课");

        await EnsurePackageCard(_db, package, now, cancellationToken);
        var lesson = new PtLesson
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            PtPackageId = package.Id,
            CoachId = request.CoachId,
            MemberId = package.MemberId,
            StartAt = start,
            Status = ClassRules.Booked,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            CreatedBy = _tenant.UserId
        };
        _db.PtLessons.Add(lesson);
        await _db.SaveChangesAsync(cancellationToken);
        return await ListPtLessonsHandler.MapOne(_db, lesson, cancellationToken);
    }

    internal static async Task EnsurePackageCard(IGymDbContext db, PtPackage package, DateTime now, CancellationToken cancellationToken)
    {
        if (package.MemberCardId is not long cardId)
            return;
        var card = await db.MemberCards.FirstOrDefaultAsync(item => item.Id == cardId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        var type = await db.CardTypes.FirstOrDefaultAsync(item => item.Id == card.CardTypeId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在");
        if (card.Status != Statuses.Active || type.Kind != CardKinds.PersonalTraining)
            throw new BusinessException(ErrorCodes.Conflict, "私教课包当前不可预约");
        if (card.EndAt is not null && card.EndAt < now)
            throw new BusinessException(ErrorCodes.CardExpired, "卡已过期");
        if ((card.RemainTimes ?? 0) <= 0)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");
    }
}

public sealed class CompletePtLessonHandler : IRequestHandler<CompletePtLessonCommand, PtLessonDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CompletePtLessonHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<PtLessonDto> Handle(CompletePtLessonCommand request, CancellationToken cancellationToken)
    {
        var lesson = await _db.PtLessons.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课不存在");
        if (lesson.Status != ClassRules.Booked)
            throw new BusinessException(ErrorCodes.Conflict, "只有已预约的私教课可以核销");
        var package = await _db.PtPackages.FirstOrDefaultAsync(item => item.Id == lesson.PtPackageId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课包不存在");
        if (package.RemainLessons <= 0)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "私教课时不足");

        var now = _time.GetUtcNow().UtcDateTime;
        var card = package.MemberCardId is long cardId
            ? await _db.MemberCards.FirstOrDefaultAsync(item => item.Id == cardId, cancellationToken)
            : null;
        var type = card is null ? null : await _db.CardTypes.FirstOrDefaultAsync(item => item.Id == card.CardTypeId, cancellationToken);
        if (card is not null)
        {
            if (card.Status is Statuses.Refunded or Statuses.Frozen)
                throw new BusinessException(ErrorCodes.Conflict, "会员卡当前状态不可核销");
            if (card.EndAt is not null && card.EndAt < now)
                throw new BusinessException(ErrorCodes.CardExpired, "卡已过期");
            if ((card.RemainTimes ?? 0) <= 0)
                throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");
        }

        package.RemainLessons -= 1;
        if (card is not null)
        {
            card.RemainTimes = (card.RemainTimes ?? 0) - 1;
            if (card.RemainTimes <= 0)
            {
                card.RemainTimes = 0;
                card.Status = Statuses.Depleted;
            }
        }

        if (card is not null && type is { Kind: CardKinds.PersonalTraining })
        {
            _db.RevenueRecognitions.Add(new RevenueRecognition
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                MemberCardId = card.Id,
                SourceType = "pt",
                Amount = ClassRules.UnitAmount(type.Price, type.Times),
                RecognizedAt = now,
                CreatedBy = _tenant.UserId
            });
        }

        lesson.Status = ClassRules.Completed;
        lesson.ConfirmedByMemberAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        return await ListPtLessonsHandler.MapOne(_db, lesson, cancellationToken);
    }
}

public sealed class CancelPtLessonHandler : IRequestHandler<CancelPtLessonCommand, PtLessonDto>
{
    private readonly IGymDbContext _db;
    public CancelPtLessonHandler(IGymDbContext db) => _db = db;

    public async Task<PtLessonDto> Handle(CancelPtLessonCommand request, CancellationToken cancellationToken)
    {
        var lesson = await _db.PtLessons.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "私教课不存在");
        if (lesson.Status != ClassRules.Booked)
            throw new BusinessException(ErrorCodes.Conflict, "只有已预约的私教课可以取消");
        lesson.Status = ClassRules.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);
        return await ListPtLessonsHandler.MapOne(_db, lesson, cancellationToken);
    }
}
