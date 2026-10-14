using System.Globalization;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Reports;

public record DashboardDto(int NewMembers, int Checkins, int ClassBookings, decimal Received, int ActiveCards);

public record DashboardQuery : IRequest<DashboardDto>;

public record MemberReportDto(int NewMembers, int Active, int Lost, int Renewals, decimal RenewalRate);

public record MemberReportQuery(DateTime? From, DateTime? To) : IRequest<MemberReportDto>;

public record CardKindReportDto(string Kind, int Active, int Expired);

public record CardReportDto(int Active, int Expired, IReadOnlyList<CardKindReportDto> ByKind);

public record CardReportQuery : IRequest<CardReportDto>;

public record HourBucketDto(int Hour, int Count);

public record DayBucketDto(string Date, int Count);

public record CheckinReportDto(int Total, IReadOnlyList<HourBucketDto> ByHour, IReadOnlyList<DayBucketDto> ByDay);

public record CheckinReportQuery(DateTime? From, DateTime? To) : IRequest<CheckinReportDto>;

public record CoachLoadDto(long CoachId, string CoachName, int Lessons);

public record ClassReportDto(int Schedules, int BookedSeats, int Capacity, decimal FillRate, IReadOnlyList<CoachLoadDto> CoachLoad);

public record ClassReportQuery(DateTime? From, DateTime? To) : IRequest<ClassReportDto>;

public record RevenueRowDto(string Period, decimal Received, decimal Refunded);

public record RevenueReportDto(decimal Received, decimal Refunded, decimal Net, IReadOnlyList<RevenueRowDto> Rows);

public record RevenueReportQuery(DateTime? From, DateTime? To, string? GroupBy) : IRequest<RevenueReportDto>;

public record StoreReportDto(long Id, string Name, int NewMembers, decimal Received);

public record StoreReportQuery(DateTime? From, DateTime? To) : IRequest<IReadOnlyList<StoreReportDto>>;

public record ExportTable(string FileName, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows);

public record ExportReportQuery(string Kind, DateTime? From, DateTime? To) : IRequest<ExportTable>;

public sealed class RevenueReportQueryValidator : AbstractValidator<RevenueReportQuery>
{
    public RevenueReportQueryValidator() =>
        RuleFor(x => x.GroupBy).Must(value => string.IsNullOrWhiteSpace(value) || value is "day" or "week" or "month").WithMessage("汇总方式无效");
}

public sealed class ExportReportQueryValidator : AbstractValidator<ExportReportQuery>
{
    public ExportReportQueryValidator() =>
        RuleFor(x => x.Kind).Must(kind => kind is "members" or "cards" or "checkins" or "classes" or "revenue").WithMessage("导出类型无效");
}

public sealed class DashboardHandler : IRequestHandler<DashboardQuery, DashboardDto>
{
    private readonly ReportReader _reader;
    public DashboardHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<DashboardDto> Handle(DashboardQuery request, CancellationToken cancellationToken) => _reader.Dashboard(cancellationToken);
}

public sealed class MemberReportHandler : IRequestHandler<MemberReportQuery, MemberReportDto>
{
    private readonly ReportReader _reader;
    public MemberReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<MemberReportDto> Handle(MemberReportQuery request, CancellationToken cancellationToken) => _reader.Members(request.From, request.To, cancellationToken);
}

public sealed class CardReportHandler : IRequestHandler<CardReportQuery, CardReportDto>
{
    private readonly ReportReader _reader;
    public CardReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<CardReportDto> Handle(CardReportQuery request, CancellationToken cancellationToken) => _reader.Cards(cancellationToken);
}

public sealed class CheckinReportHandler : IRequestHandler<CheckinReportQuery, CheckinReportDto>
{
    private readonly ReportReader _reader;
    public CheckinReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<CheckinReportDto> Handle(CheckinReportQuery request, CancellationToken cancellationToken) => _reader.Checkins(request.From, request.To, cancellationToken);
}

public sealed class ClassReportHandler : IRequestHandler<ClassReportQuery, ClassReportDto>
{
    private readonly ReportReader _reader;
    public ClassReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<ClassReportDto> Handle(ClassReportQuery request, CancellationToken cancellationToken) => _reader.Classes(request.From, request.To, cancellationToken);
}

public sealed class RevenueReportHandler : IRequestHandler<RevenueReportQuery, RevenueReportDto>
{
    private readonly ReportReader _reader;
    public RevenueReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<RevenueReportDto> Handle(RevenueReportQuery request, CancellationToken cancellationToken) => _reader.Revenue(request.From, request.To, request.GroupBy, cancellationToken);
}

public sealed class StoreReportHandler : IRequestHandler<StoreReportQuery, IReadOnlyList<StoreReportDto>>
{
    private readonly ReportReader _reader;
    public StoreReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<IReadOnlyList<StoreReportDto>> Handle(StoreReportQuery request, CancellationToken cancellationToken) => _reader.Stores(request.From, request.To, cancellationToken);
}

public sealed class ExportReportHandler : IRequestHandler<ExportReportQuery, ExportTable>
{
    private readonly ReportReader _reader;
    public ExportReportHandler(IGymDbContext db, TimeProvider time) => _reader = new ReportReader(db, time);
    public Task<ExportTable> Handle(ExportReportQuery request, CancellationToken cancellationToken) => _reader.Export(request.Kind, request.From, request.To, cancellationToken);
}

internal sealed class ReportReader
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public ReportReader(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<DashboardDto> Dashboard(CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.DayRange(FinanceClock.ChinaToday(_time));
        var newMembers = await _db.Members.CountAsync(item => item.CreatedAt >= start && item.CreatedAt < end, cancellationToken);
        var checkins = await _db.Checkins.CountAsync(item => item.CheckinAt >= start && item.CheckinAt < end, cancellationToken);
        var bookings = await _db.ClassBookings.CountAsync(item => item.BookedAt >= start && item.BookedAt < end, cancellationToken);
        var amounts = await _db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.PaidAt != null && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => item.Amount)
            .ToListAsync(cancellationToken);
        var received = FinanceRules.Round(amounts.Sum());
        var activeCards = await _db.MemberCards.CountAsync(item => item.Status == Statuses.Active, cancellationToken);
        return new DashboardDto(newMembers, checkins, bookings, received, activeCards);
    }

    public async Task<MemberReportDto> Members(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        var created = await _db.Members.CountAsync(item => item.CreatedAt >= start && item.CreatedAt < end, cancellationToken);
        var active = await _db.Members.CountAsync(item => item.Status == Statuses.Active, cancellationToken);
        var lost = await _db.Members.CountAsync(item => item.Status != Statuses.Active, cancellationToken);
        var renewals = await _db.CardOperations.CountAsync(item => item.OpType == "renew" && item.CreatedAt >= start && item.CreatedAt < end, cancellationToken);
        var rate = active == 0 ? 0 : Math.Round(renewals / (decimal)active, 4, MidpointRounding.AwayFromZero);
        return new MemberReportDto(created, active, lost, renewals, rate);
    }

    public async Task<CardReportDto> Cards(CancellationToken cancellationToken)
    {
        var rows = await _db.MemberCards.AsNoTracking()
            .Join(_db.CardTypes.AsNoTracking(), card => card.CardTypeId, type => type.Id, (card, type) => new { type.Kind, card.Status })
            .ToListAsync(cancellationToken);
        var byKind = CardKinds.All.Select(kind =>
        {
            var items = rows.Where(item => item.Kind == kind).ToList();
            return new CardKindReportDto(kind, items.Count(item => item.Status == Statuses.Active), items.Count(item => item.Status == Statuses.Expired));
        }).ToList();
        return new CardReportDto(byKind.Sum(item => item.Active), byKind.Sum(item => item.Expired), byKind);
    }

    public async Task<CheckinReportDto> Checkins(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        var rows = await _db.Checkins.AsNoTracking()
            .Where(item => item.CheckinAt >= start && item.CheckinAt < end)
            .Select(item => item.CheckinAt)
            .ToListAsync(cancellationToken);
        var byHour = Enumerable.Range(0, 24)
            .Select(hour => new HourBucketDto(hour, rows.Count(item => AppClock.ToChina(item).Hour == hour)))
            .ToList();
        var byDay = rows.GroupBy(item => AppClock.ToChina(item).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .OrderBy(group => group.Key)
            .Select(group => new DayBucketDto(group.Key, group.Count()))
            .ToList();
        return new CheckinReportDto(rows.Count, byHour, byDay);
    }

    public async Task<ClassReportDto> Classes(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        var schedules = await _db.ClassSchedules.AsNoTracking()
            .Where(item => item.StartAt >= start && item.StartAt < end && item.Status != ClassRules.Cancelled)
            .Select(item => new { item.CoachId, item.Capacity, item.BookedCount })
            .ToListAsync(cancellationToken);
        var capacity = schedules.Sum(item => item.Capacity);
        var booked = schedules.Sum(item => item.BookedCount);
        var fill = capacity == 0 ? 0 : Math.Round(booked / (decimal)capacity, 4, MidpointRounding.AwayFromZero);
        var coachIds = schedules.Where(item => item.CoachId != null).Select(item => item.CoachId!.Value).Distinct().ToList();
        var users = await _db.Users.AsNoTracking().Where(item => coachIds.Contains(item.Id)).ToListAsync(cancellationToken);
        var load = schedules.GroupBy(item => item.CoachId ?? 0)
            .Select(group =>
            {
                var user = users.FirstOrDefault(item => item.Id == group.Key);
                return new CoachLoadDto(group.Key, user?.DisplayName ?? user?.UserName ?? "未分配", group.Count());
            })
            .OrderByDescending(item => item.Lessons)
            .ToList();
        return new ClassReportDto(schedules.Count, booked, capacity, fill, load);
    }

    public async Task<RevenueReportDto> Revenue(DateTime? from, DateTime? to, string? groupBy, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        var mode = string.IsNullOrWhiteSpace(groupBy) ? "day" : groupBy;
        var payments = await _db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.PaidAt != null && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { At = item.PaidAt!.Value, item.Amount })
            .ToListAsync(cancellationToken);
        var refunds = await _db.Refunds.AsNoTracking()
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => new { item.CreatedAt, item.Amount })
            .ToListAsync(cancellationToken);
        var periods = payments.Select(item => Period(item.At, mode))
            .Concat(refunds.Select(item => Period(item.CreatedAt, mode)))
            .Distinct()
            .OrderBy(item => item)
            .ToList();
        var rows = periods.Select(period =>
        {
            var received = FinanceRules.Round(payments.Where(item => Period(item.At, mode) == period).Sum(item => item.Amount));
            var refunded = FinanceRules.Round(refunds.Where(item => Period(item.CreatedAt, mode) == period).Sum(item => item.Amount));
            return new RevenueRowDto(period, received, refunded);
        }).ToList();
        var totalReceived = FinanceRules.Round(rows.Sum(item => item.Received));
        var totalRefunded = FinanceRules.Round(rows.Sum(item => item.Refunded));
        return new RevenueReportDto(totalReceived, totalRefunded, FinanceRules.Round(totalReceived - totalRefunded), rows);
    }

    public async Task<IReadOnlyList<StoreReportDto>> Stores(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        var stores = await _db.Stores.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken);
        var members = await _db.Members.AsNoTracking()
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => item.StoreId)
            .ToListAsync(cancellationToken);
        var payments = await _db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.PaidAt != null && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { item.StoreId, item.Amount })
            .ToListAsync(cancellationToken);
        return stores.Select(store => new StoreReportDto(
            store.Id,
            store.Name,
            members.Count(item => item == store.Id),
            FinanceRules.Round(payments.Where(item => item.StoreId == store.Id).Sum(item => item.Amount)))).ToList();
    }

    public async Task<ExportTable> Export(string kind, DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(from, to, _time);
        return kind switch
        {
            "cards" => await ExportCards(cancellationToken),
            "checkins" => await ExportCheckins(start, end, cancellationToken),
            "classes" => await ExportClasses(start, end, cancellationToken),
            "revenue" => await ExportRevenue(from, to, cancellationToken),
            _ => await ExportMembers(start, end, cancellationToken)
        };
    }

    private async Task<ExportTable> ExportMembers(DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        var rows = await _db.Members.AsNoTracking()
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new { item.Name, item.Status, item.CreatedAt })
            .ToListAsync(cancellationToken);
        return new ExportTable("members.xlsx", ["姓名", "状态", "创建时间"], rows.Select(item => (IReadOnlyList<string>)new[]
        {
            item.Name, item.Status, AppClock.ToChina(item.CreatedAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
        }).ToList());
    }

    private async Task<ExportTable> ExportCards(CancellationToken cancellationToken)
    {
        var rows = await _db.MemberCards.AsNoTracking()
            .Join(_db.CardTypes.AsNoTracking(), card => card.CardTypeId, type => type.Id, (card, type) => new { card.CardNo, type.Kind, card.Status })
            .ToListAsync(cancellationToken);
        return new ExportTable("cards.xlsx", ["卡号", "卡种", "状态"], rows.Select(item => (IReadOnlyList<string>)new[] { item.CardNo, item.Kind, item.Status }).ToList());
    }

    private async Task<ExportTable> ExportCheckins(DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        var rows = await _db.Checkins.AsNoTracking()
            .Where(item => item.CheckinAt >= start && item.CheckinAt < end)
            .OrderByDescending(item => item.CheckinAt)
            .Select(item => new { item.CheckinAt, item.Method })
            .ToListAsync(cancellationToken);
        return new ExportTable("checkins.xlsx", ["时间", "方式"], rows.Select(item => (IReadOnlyList<string>)new[]
        {
            AppClock.ToChina(item.CheckinAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), item.Method
        }).ToList());
    }

    private async Task<ExportTable> ExportClasses(DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        var rows = await _db.ClassSchedules.AsNoTracking()
            .Where(item => item.StartAt >= start && item.StartAt < end)
            .OrderBy(item => item.StartAt)
            .Select(item => new { item.StartAt, item.Capacity, item.BookedCount, item.CoachId })
            .ToListAsync(cancellationToken);
        var coachIds = rows.Where(item => item.CoachId != null).Select(item => item.CoachId!.Value).Distinct().ToList();
        var users = await _db.Users.AsNoTracking().Where(item => coachIds.Contains(item.Id)).ToListAsync(cancellationToken);
        return new ExportTable("classes.xlsx", ["开始时间", "容量", "已约", "教练"], rows.Select(item =>
        {
            var user = users.FirstOrDefault(row => row.Id == item.CoachId);
            return (IReadOnlyList<string>)new[]
            {
                AppClock.ToChina(item.StartAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                item.Capacity.ToString(CultureInfo.InvariantCulture),
                item.BookedCount.ToString(CultureInfo.InvariantCulture),
                user?.DisplayName ?? user?.UserName ?? ""
            };
        }).ToList());
    }

    private async Task<ExportTable> ExportRevenue(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var report = await Revenue(from, to, "day", cancellationToken);
        return new ExportTable("revenue.xlsx", ["期间", "收款", "退款"], report.Rows.Select(item => (IReadOnlyList<string>)new[]
        {
            item.Period,
            item.Received.ToString(CultureInfo.InvariantCulture),
            item.Refunded.ToString(CultureInfo.InvariantCulture)
        }).ToList());
    }

    private static string Period(DateTime utc, string groupBy)
    {
        var china = AppClock.ToChina(utc);
        return groupBy switch
        {
            "month" => china.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            "week" => $"{ISOWeek.GetYear(china)}-W{ISOWeek.GetWeekOfYear(china):00}",
            _ => china.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }
}
