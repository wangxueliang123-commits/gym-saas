using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Cards;
using Gym.Application.Clients;
using Gym.Domain.Cards;
using Gym.Domain.Operations;
using Gym.Domain.Sales;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Operations;

public record CardApprovalDto(long Id, long MemberCardId, string OpType, string? Payload, decimal Amount, string Status, string? Reason, long? ApproverId, DateTime? DecidedAt, DateTime CreatedAt);

public record CreateCardApprovalCommand(long MemberCardId, string OpType, decimal Amount, string? Payload, string? Reason) : IRequest<CardApprovalDto>;

public record ListCardApprovalsQuery(string? Status) : IRequest<IReadOnlyList<CardApprovalDto>>;

public record DecideCardApprovalCommand(long Id, bool Approve, string? Reason) : IRequest<CardApprovalDto>;

public record ShiftDto(long Id, string ShiftName, DateTime StartedAt, DateTime? EndedAt, long OperatorId, long? NextOperatorId, decimal CashOpen, decimal CashClose, decimal CashSales, string? Note, string Status);

public record OpenShiftCommand(string ShiftName, decimal CashOpen, string? Note) : IRequest<ShiftDto>;

public record CloseShiftCommand(long Id, decimal CashClose, long? NextOperatorId, string? Note) : IRequest<ShiftDto>;

public record ListShiftsQuery : IRequest<IReadOnlyList<ShiftDto>>;

public record StaffShiftDto(long Id, long EmployeeId, DateTime WorkDate, string StartTime, string EndTime);

public record CreateStaffShiftCommand(long EmployeeId, DateTime WorkDate, string StartTime, string EndTime) : IRequest<StaffShiftDto>;

public record ListStaffShiftsQuery(DateTime? From, DateTime? To, long? EmployeeId) : IRequest<IReadOnlyList<StaffShiftDto>>;

public record AttendanceDto(long Id, long EmployeeId, DateTime WorkDate, DateTime? CheckInAt, DateTime? CheckOutAt, string Status);

public record ClockAttendanceCommand(long EmployeeId, bool CheckOut) : IRequest<AttendanceDto>;

public record ListAttendanceQuery(DateTime? From, DateTime? To, long? EmployeeId) : IRequest<IReadOnlyList<AttendanceDto>>;

public record MaintenanceDto(long Id, long? DeviceId, string Kind, string Title, string? Content, string Status, DateTime ReportedAt, DateTime? FinishedAt);

public record CreateMaintenanceCommand(long? DeviceId, string Kind, string Title, string? Content) : IRequest<MaintenanceDto>;

public record UpdateMaintenanceCommand(long Id, string Status) : IRequest<MaintenanceDto>;

public record ListMaintenanceQuery(string? Status) : IRequest<IReadOnlyList<MaintenanceDto>>;

public record ClassReviewDto(long Id, long ScheduleId, long? BookingId, long MemberId, int Score, string? Comment, DateTime CreatedAt);

public record CreateClassReviewCommand(long ScheduleId, long MemberId, int Score, string? Comment, long? BookingId) : IRequest<ClassReviewDto>;

public record ListClassReviewsQuery(long ScheduleId) : IRequest<IReadOnlyList<ClassReviewDto>>;

public record DormantMemberDto(long Id, string Name, string Phone, DateTime? LastCheckinAt, int IdleDays);

public record ListDormantMembersQuery(int Days) : IRequest<IReadOnlyList<DormantMemberDto>>;

public record RecallMembersCommand(List<long> MemberIds, string Content) : IRequest<RecallResult>;

public record RecallResult(int Sent, int Failed);

public sealed class CreateCardApprovalCommandValidator : AbstractValidator<CreateCardApprovalCommand>
{
    public CreateCardApprovalCommandValidator()
    {
        RuleFor(x => x.MemberCardId).GreaterThan(0);
        RuleFor(x => x.OpType).Must(type => CardApprovalTypes.All.Contains(type)).WithMessage("卡务类型无效");
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Reason).MaximumLength(200);
        RuleFor(x => x.Payload).MaximumLength(4000);
    }
}

public sealed class OpenShiftCommandValidator : AbstractValidator<OpenShiftCommand>
{
    public OpenShiftCommandValidator()
    {
        RuleFor(x => x.ShiftName).Must(name => ShiftNames.All.Contains(name)).WithMessage("班次无效");
        RuleFor(x => x.CashOpen).GreaterThanOrEqualTo(0);
    }
}

public sealed class CloseShiftCommandValidator : AbstractValidator<CloseShiftCommand>
{
    public CloseShiftCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.CashClose).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateStaffShiftCommandValidator : AbstractValidator<CreateStaffShiftCommand>
{
    public CreateStaffShiftCommandValidator()
    {
        RuleFor(x => x.EmployeeId).GreaterThan(0);
        RuleFor(x => x.StartTime).Matches("^([01][0-9]|2[0-3]):[0-5][0-9]$").WithMessage("上班时间格式为 HH:mm");
        RuleFor(x => x.EndTime).Matches("^([01][0-9]|2[0-3]):[0-5][0-9]$").WithMessage("下班时间格式为 HH:mm");
    }
}

public sealed class CreateMaintenanceCommandValidator : AbstractValidator<CreateMaintenanceCommand>
{
    public CreateMaintenanceCommandValidator()
    {
        RuleFor(x => x.Kind).Must(kind => MaintenanceKinds.All.Contains(kind)).WithMessage("维保类型无效");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Content).MaximumLength(2000);
    }
}

public sealed class CreateClassReviewCommandValidator : AbstractValidator<CreateClassReviewCommand>
{
    public CreateClassReviewCommandValidator()
    {
        RuleFor(x => x.ScheduleId).GreaterThan(0);
        RuleFor(x => x.Score).InclusiveBetween(1, 5).WithMessage("评分须在 1 到 5 之间");
        RuleFor(x => x.Comment).MaximumLength(200);
    }
}

public sealed class RecallMembersCommandValidator : AbstractValidator<RecallMembersCommand>
{
    public RecallMembersCommandValidator()
    {
        RuleFor(x => x.MemberIds).NotEmpty().Must(ids => ids.Count <= 100).WithMessage("一次最多召回 100 人");
        RuleFor(x => x.Content).NotEmpty().MaximumLength(200).WithMessage("召回内容不能为空");
    }
}

public sealed class CreateCardApprovalHandler : IRequestHandler<CreateCardApprovalCommand, CardApprovalDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateCardApprovalHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CardApprovalDto> Handle(CreateCardApprovalCommand request, CancellationToken cancellationToken)
    {
        if (!await _db.MemberCards.AnyAsync(item => item.Id == request.MemberCardId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        var pending = await _db.CardApprovals.AnyAsync(item => item.MemberCardId == request.MemberCardId && item.OpType == request.OpType && item.Status == ApprovalStatuses.Pending, cancellationToken);
        if (pending)
            throw new BusinessException(ErrorCodes.Conflict, "已有待审批的同类申请");
        var row = new CardApproval
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberCardId = request.MemberCardId,
            OpType = request.OpType,
            Amount = request.Amount,
            Payload = request.Payload,
            Reason = request.Reason,
            Status = ApprovalStatuses.Pending,
            CreatedBy = _tenant.UserId
        };
        _db.CardApprovals.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    internal static CardApprovalDto Map(CardApproval item) => new(
        item.Id, item.MemberCardId, item.OpType, item.Payload, item.Amount, item.Status, item.Reason, item.ApproverId, item.DecidedAt, item.CreatedAt);
}

public sealed class ListCardApprovalsHandler : IRequestHandler<ListCardApprovalsQuery, IReadOnlyList<CardApprovalDto>>
{
    private readonly IGymDbContext _db;
    public ListCardApprovalsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CardApprovalDto>> Handle(ListCardApprovalsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.CardApprovals.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        var rows = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(CreateCardApprovalHandler.Map).ToList();
    }
}

public sealed class DecideCardApprovalHandler : IRequestHandler<DecideCardApprovalCommand, CardApprovalDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public DecideCardApprovalHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CardApprovalDto> Handle(DecideCardApprovalCommand request, CancellationToken cancellationToken)
    {
        var row = await _db.CardApprovals.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "审批单不存在");
        if (row.Status != ApprovalStatuses.Pending)
            throw new BusinessException(ErrorCodes.Conflict, "审批单已处理");
        var now = _time.GetUtcNow().UtcDateTime;
        row.Status = request.Approve ? ApprovalStatuses.Approved : ApprovalStatuses.Rejected;
        row.ApproverId = _tenant.UserId;
        row.DecidedAt = now;
        if (!string.IsNullOrWhiteSpace(request.Reason))
            row.Reason = request.Reason.Trim();
        if (request.Approve)
        {
            _db.CardOperations.Add(new CardOperation
            {
                TenantId = row.TenantId,
                StoreId = row.StoreId,
                MemberCardId = row.MemberCardId,
                OpType = "approval",
                Amount = row.Amount,
                After = JsonSerializer.Serialize(new { row.OpType, row.Status, row.Payload }, JsonDefaults.Options),
                OperatorId = _tenant.UserId,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return CreateCardApprovalHandler.Map(row);
    }
}

public sealed class OpenShiftHandler : IRequestHandler<OpenShiftCommand, ShiftDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public OpenShiftHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ShiftDto> Handle(OpenShiftCommand request, CancellationToken cancellationToken)
    {
        if (await _db.ShiftHandovers.AnyAsync(item => item.Status == ShiftStatuses.Open, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "当前已有未结束的班次");
        var row = new ShiftHandover
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ShiftName = request.ShiftName,
            StartedAt = _time.GetUtcNow().UtcDateTime,
            OperatorId = _tenant.UserId,
            CashOpen = request.CashOpen,
            Note = request.Note,
            Status = ShiftStatuses.Open,
            CreatedBy = _tenant.UserId
        };
        _db.ShiftHandovers.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    internal static ShiftDto Map(ShiftHandover item) => new(
        item.Id, item.ShiftName, item.StartedAt, item.EndedAt, item.OperatorId, item.NextOperatorId,
        item.CashOpen, item.CashClose, item.CashSales, item.Note, item.Status);
}

public sealed class CloseShiftHandler : IRequestHandler<CloseShiftCommand, ShiftDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public CloseShiftHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<ShiftDto> Handle(CloseShiftCommand request, CancellationToken cancellationToken)
    {
        var row = await _db.ShiftHandovers.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "班次不存在");
        if (row.Status != ShiftStatuses.Open)
            throw new BusinessException(ErrorCodes.Conflict, "班次已结束");
        var now = _time.GetUtcNow().UtcDateTime;
        var amounts = await _db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.Channel == PayChannels.Cash && item.PaidAt != null && item.PaidAt >= row.StartedAt && item.PaidAt <= now)
            .Select(item => item.Amount)
            .ToListAsync(cancellationToken);
        row.CashSales = amounts.Sum();
        row.CashClose = request.CashClose;
        row.NextOperatorId = request.NextOperatorId;
        row.EndedAt = now;
        row.Status = ShiftStatuses.Closed;
        if (!string.IsNullOrWhiteSpace(request.Note))
            row.Note = request.Note.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return OpenShiftHandler.Map(row);
    }
}

public sealed class ListShiftsHandler : IRequestHandler<ListShiftsQuery, IReadOnlyList<ShiftDto>>
{
    private readonly IGymDbContext _db;
    public ListShiftsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ShiftDto>> Handle(ListShiftsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.ShiftHandovers.AsNoTracking().OrderByDescending(item => item.StartedAt).ToListAsync(cancellationToken);
        return rows.Select(OpenShiftHandler.Map).ToList();
    }
}

public sealed class CreateStaffShiftHandler : IRequestHandler<CreateStaffShiftCommand, StaffShiftDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateStaffShiftHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<StaffShiftDto> Handle(CreateStaffShiftCommand request, CancellationToken cancellationToken)
    {
        if (!await _db.Employees.AnyAsync(item => item.Id == request.EmployeeId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "员工不存在");
        var row = new StaffShift
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            EmployeeId = request.EmployeeId,
            WorkDate = WorkClock.Normalize(request.WorkDate),
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            CreatedBy = _tenant.UserId
        };
        _db.StaffShifts.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return new StaffShiftDto(row.Id, row.EmployeeId, row.WorkDate, row.StartTime, row.EndTime);
    }
}

public sealed class ListStaffShiftsHandler : IRequestHandler<ListStaffShiftsQuery, IReadOnlyList<StaffShiftDto>>
{
    private readonly IGymDbContext _db;
    public ListStaffShiftsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<StaffShiftDto>> Handle(ListStaffShiftsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.StaffShifts.AsNoTracking().AsQueryable();
        if (request.EmployeeId is long employeeId)
            query = query.Where(item => item.EmployeeId == employeeId);
        if (request.From is DateTime from && from != default)
            query = query.Where(item => item.WorkDate >= WorkClock.Normalize(from));
        if (request.To is DateTime to && to != default)
            query = query.Where(item => item.WorkDate < WorkClock.Normalize(to).AddDays(1));
        var rows = await query.OrderBy(item => item.WorkDate).ThenBy(item => item.StartTime).ToListAsync(cancellationToken);
        return rows.Select(item => new StaffShiftDto(item.Id, item.EmployeeId, item.WorkDate, item.StartTime, item.EndTime)).ToList();
    }
}

public sealed class ClockAttendanceHandler : IRequestHandler<ClockAttendanceCommand, AttendanceDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public ClockAttendanceHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<AttendanceDto> Handle(ClockAttendanceCommand request, CancellationToken cancellationToken)
    {
        var employeeId = request.EmployeeId;
        if (employeeId <= 0)
        {
            employeeId = await _db.Employees.Where(item => item.UserId == _tenant.UserId).Select(item => item.Id).FirstOrDefaultAsync(cancellationToken);
            if (employeeId <= 0)
                throw new BusinessException(ErrorCodes.NotFound, "员工不存在");
        }
        else if (!await _db.Employees.AnyAsync(item => item.Id == employeeId, cancellationToken))
        {
            throw new BusinessException(ErrorCodes.NotFound, "员工不存在");
        }

        var now = _time.GetUtcNow().UtcDateTime;
        var workDate = WorkClock.Today(now);
        var row = await _db.AttendanceRecords.FirstOrDefaultAsync(item => item.EmployeeId == employeeId && item.WorkDate == workDate, cancellationToken);
        if (request.CheckOut)
        {
            if (row is null)
                throw new BusinessException(ErrorCodes.Conflict, "今天还没有上班打卡");
            row.CheckOutAt ??= now;
        }
        else if (row is null)
        {
            var status = await LateStatus(_db, employeeId, workDate, now, cancellationToken);
            row = new AttendanceRecord
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                EmployeeId = employeeId,
                WorkDate = workDate,
                CheckInAt = now,
                Status = status,
                CreatedBy = _tenant.UserId
            };
            _db.AttendanceRecords.Add(row);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new AttendanceDto(row.Id, row.EmployeeId, row.WorkDate, row.CheckInAt, row.CheckOutAt, row.Status);
    }

    private static async Task<string> LateStatus(IGymDbContext db, long employeeId, DateTime workDate, DateTime now, CancellationToken cancellationToken)
    {
        var shift = await db.StaffShifts.AsNoTracking()
            .Where(item => item.EmployeeId == employeeId && item.WorkDate == workDate)
            .OrderBy(item => item.StartTime)
            .FirstOrDefaultAsync(cancellationToken);
        if (shift is null || !TimeSpan.TryParse(shift.StartTime, out var start))
            return AttendanceStatuses.Present;
        var china = AppClock.ToChina(now).TimeOfDay;
        return china > start.Add(TimeSpan.FromMinutes(15)) ? AttendanceStatuses.Late : AttendanceStatuses.Present;
    }
}

public sealed class ListAttendanceHandler : IRequestHandler<ListAttendanceQuery, IReadOnlyList<AttendanceDto>>
{
    private readonly IGymDbContext _db;
    public ListAttendanceHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<AttendanceDto>> Handle(ListAttendanceQuery request, CancellationToken cancellationToken)
    {
        var query = _db.AttendanceRecords.AsNoTracking().AsQueryable();
        if (request.EmployeeId is long employeeId)
            query = query.Where(item => item.EmployeeId == employeeId);
        if (request.From is DateTime from && from != default)
            query = query.Where(item => item.WorkDate >= WorkClock.Normalize(from));
        if (request.To is DateTime to && to != default)
            query = query.Where(item => item.WorkDate < WorkClock.Normalize(to).AddDays(1));
        var rows = await query.OrderByDescending(item => item.WorkDate).ToListAsync(cancellationToken);
        return rows.Select(item => new AttendanceDto(item.Id, item.EmployeeId, item.WorkDate, item.CheckInAt, item.CheckOutAt, item.Status)).ToList();
    }
}

public sealed class CreateMaintenanceHandler : IRequestHandler<CreateMaintenanceCommand, MaintenanceDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CreateMaintenanceHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MaintenanceDto> Handle(CreateMaintenanceCommand request, CancellationToken cancellationToken)
    {
        if (request.DeviceId is long deviceId && !await _db.Devices.AnyAsync(item => item.Id == deviceId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "设备不存在");
        var row = new MaintenanceOrder
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            DeviceId = request.DeviceId,
            Kind = request.Kind,
            Title = request.Title.Trim(),
            Content = request.Content,
            Status = MaintenanceStatuses.Open,
            ReportedAt = _time.GetUtcNow().UtcDateTime,
            CreatedBy = _tenant.UserId
        };
        _db.MaintenanceOrders.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    internal static MaintenanceDto Map(MaintenanceOrder item) => new(item.Id, item.DeviceId, item.Kind, item.Title, item.Content, item.Status, item.ReportedAt, item.FinishedAt);
}

public sealed class UpdateMaintenanceHandler : IRequestHandler<UpdateMaintenanceCommand, MaintenanceDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public UpdateMaintenanceHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<MaintenanceDto> Handle(UpdateMaintenanceCommand request, CancellationToken cancellationToken)
    {
        if (!MaintenanceStatuses.All.Contains(request.Status))
            throw new BusinessException(ErrorCodes.ValidationFailed, "维保状态无效");
        var row = await _db.MaintenanceOrders.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "维保单不存在");
        row.Status = request.Status;
        if (request.Status == MaintenanceStatuses.Done)
            row.FinishedAt ??= _time.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return CreateMaintenanceHandler.Map(row);
    }
}

public sealed class ListMaintenanceHandler : IRequestHandler<ListMaintenanceQuery, IReadOnlyList<MaintenanceDto>>
{
    private readonly IGymDbContext _db;
    public ListMaintenanceHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<MaintenanceDto>> Handle(ListMaintenanceQuery request, CancellationToken cancellationToken)
    {
        var query = _db.MaintenanceOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        var rows = await query.OrderByDescending(item => item.ReportedAt).ToListAsync(cancellationToken);
        return rows.Select(CreateMaintenanceHandler.Map).ToList();
    }
}

public sealed class CreateClassReviewHandler : IRequestHandler<CreateClassReviewCommand, ClassReviewDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateClassReviewHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ClassReviewDto> Handle(CreateClassReviewCommand request, CancellationToken cancellationToken)
    {
        var memberId = string.Equals(_tenant.Actor, ClientActors.Member, StringComparison.Ordinal) ? _tenant.UserId : request.MemberId;
        if (memberId <= 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "请指定会员");
        if (!await _db.ClassSchedules.AnyAsync(item => item.Id == request.ScheduleId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "排课不存在");
        if (!await _db.Members.AnyAsync(item => item.Id == memberId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        if (await _db.ClassReviews.AnyAsync(item => item.ScheduleId == request.ScheduleId && item.MemberId == memberId, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "已经评价过这节课");
        var row = new ClassReview
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ScheduleId = request.ScheduleId,
            BookingId = request.BookingId,
            MemberId = memberId,
            Score = request.Score,
            Comment = request.Comment?.Trim(),
            CreatedBy = _tenant.UserId
        };
        _db.ClassReviews.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return new ClassReviewDto(row.Id, row.ScheduleId, row.BookingId, row.MemberId, row.Score, row.Comment, row.CreatedAt);
    }
}

public sealed class ListClassReviewsHandler : IRequestHandler<ListClassReviewsQuery, IReadOnlyList<ClassReviewDto>>
{
    private readonly IGymDbContext _db;
    public ListClassReviewsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ClassReviewDto>> Handle(ListClassReviewsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.ClassReviews.AsNoTracking()
            .Where(item => item.ScheduleId == request.ScheduleId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new ClassReviewDto(item.Id, item.ScheduleId, item.BookingId, item.MemberId, item.Score, item.Comment, item.CreatedAt)).ToList();
    }
}

public sealed class ListDormantMembersHandler : IRequestHandler<ListDormantMembersQuery, IReadOnlyList<DormantMemberDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly TimeProvider _time;

    public ListDormantMembersHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _time = time;
    }

    public async Task<IReadOnlyList<DormantMemberDto>> Handle(ListDormantMembersQuery request, CancellationToken cancellationToken)
    {
        var days = request.Days < 1 ? 30 : Math.Min(request.Days, 3650);
        var now = _time.GetUtcNow().UtcDateTime;
        var cutoff = now.AddDays(-days);
        var members = await _db.Members.AsNoTracking()
            .Where(item => item.Status == Statuses.Active)
            .Select(item => new { item.Id, item.Name, item.PhoneEnc, item.CreatedAt })
            .ToListAsync(cancellationToken);
        var checkins = await _db.Checkins.AsNoTracking()
            .Select(item => new { item.MemberId, item.CheckinAt })
            .ToListAsync(cancellationToken);
        var last = checkins.GroupBy(item => item.MemberId).ToDictionary(group => group.Key, group => group.Max(item => item.CheckinAt));
        var sensitive = _tenant.HasPermission(PermissionCodes.MemberViewSensitive);
        var result = new List<DormantMemberDto>();
        foreach (var member in members)
        {
            last.TryGetValue(member.Id, out var seen);
            var baseline = seen == default ? member.CreatedAt : seen;
            if (baseline > cutoff)
                continue;
            var plain = string.IsNullOrWhiteSpace(member.PhoneEnc) ? "" : _phones.Decrypt(member.PhoneEnc);
            var phone = sensitive ? plain : PhoneMask.Apply(plain);
            var idle = (int)Math.Floor((now - baseline).TotalDays);
            result.Add(new DormantMemberDto(member.Id, member.Name, phone, seen == default ? null : seen, idle));
        }

        return result.OrderByDescending(item => item.IdleDays).ToList();
    }
}

public sealed class RecallMembersHandler : IRequestHandler<RecallMembersCommand, RecallResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly ISmsProvider _sms;

    public RecallMembersHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, ISmsProvider sms)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _sms = sms;
    }

    public async Task<RecallResult> Handle(RecallMembersCommand request, CancellationToken cancellationToken)
    {
        var ids = request.MemberIds.Distinct().ToList();
        var members = await _db.Members.Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        if (members.Count != ids.Count)
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var sent = 0;
        var failed = 0;
        foreach (var member in members)
        {
            var phone = string.IsNullOrWhiteSpace(member.PhoneEnc) ? "" : _phones.Decrypt(member.PhoneEnc);
            string? providerRef = null;
            var status = MessageSendStatuses.Sent;
            if (string.IsNullOrWhiteSpace(phone))
                status = MessageSendStatuses.Failed;
            else
                providerRef = await _sms.SendAsync(phone, request.Content.Trim(), cancellationToken);
            if (string.IsNullOrWhiteSpace(providerRef))
                status = MessageSendStatuses.Failed;
            if (status == MessageSendStatuses.Sent)
                sent++;
            else
                failed++;
            _db.MessageSends.Add(new MessageSend
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                TemplateId = 0,
                MemberId = member.Id,
                Channel = MessageChannels.Sms,
                Target = PhoneMask.Apply(phone),
                Status = status,
                ProviderRef = providerRef,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new RecallResult(sent, failed);
    }
}

internal static class WorkClock
{
    public static DateTime Normalize(DateTime value) =>
        value.TimeOfDay == TimeSpan.Zero
            ? AppClock.ChinaToUtc(DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified))
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    public static DateTime Today(DateTime utcNow)
    {
        var china = AppClock.ToChina(utcNow).Date;
        return AppClock.ChinaToUtc(DateTime.SpecifyKind(china, DateTimeKind.Unspecified));
    }
}
