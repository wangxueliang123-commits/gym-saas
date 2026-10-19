using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Checkins;
using Gym.Application.Finance;
using Gym.Domain.Checkins;
using Gym.Domain.Finance;
using Gym.Domain.Operations;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Operations;

public record LockerDto(long Id, string No, string Status, long? RentalId, long? MemberId, string? MemberName, DateTime? RentedAt);

public record LockerRentalDto(long Id, long LockerId, string LockerNo, long MemberId, string MemberName, DateTime StartAt, DateTime? EndAt);

public record CreateLockerCommand(string No) : IRequest<LockerDto>;

public record ListLockersQuery : IRequest<IReadOnlyList<LockerDto>>;

public record ListLockerRentalsQuery(long? LockerId, long? MemberId) : IRequest<IReadOnlyList<LockerRentalDto>>;

public record RentLockerCommand(long LockerId, long MemberId) : IRequest<LockerRentalDto>;

public record AssignLockerCommand(long MemberId) : IRequest<LockerRentalDto>;

public record ReleaseLockerCommand(long Id) : IRequest<LockerRentalDto>;

public record VenueDto(long Id, string Name, decimal HourlyPrice);

public record CreateVenueCommand(string Name, decimal HourlyPrice) : IRequest<VenueDto>;

public record ListVenuesQuery : IRequest<IReadOnlyList<VenueDto>>;

public record VenueBookingDto(
    long Id,
    long VenueId,
    string VenueName,
    long? MemberId,
    string? MemberName,
    DateTime StartAt,
    DateTime EndAt,
    string Status,
    decimal Amount);

public record CreateVenueBookingResult(VenueBookingDto Booking, long? OrderId);

public record CreateVenueBookingCommand(long VenueId, long? MemberId, DateTime StartAt, DateTime EndAt, List<PaymentLine>? Payments) : IRequest<CreateVenueBookingResult>;

public record ListVenueBookingsQuery(long? VenueId, DateTime? From, DateTime? To) : IRequest<IReadOnlyList<VenueBookingDto>>;

public record CancelVenueBookingCommand(long Id) : IRequest<VenueBookingDto>;

public record DeviceDto(long Id, string Type, string? Brand, string? Ip, int? Port, string Status, bool HasSecret, string? Secret);

public record CreateDeviceCommand(string Type, string? Brand, string? Ip, int? Port) : IRequest<DeviceDto>;

public record ListDevicesQuery : IRequest<IReadOnlyList<DeviceDto>>;

public record OpenDeviceCommand(long Id) : IRequest<DeviceCommandResult>;

public record SyncDeviceFacesCommand(long Id) : IRequest<DeviceCommandResult>;

public record DeviceCommandResult(long DeviceId, bool Accepted, DateTime At);

public record ProductDto(long Id, string Name, decimal Price, int Stock, bool LowStock);

public record CreateProductCommand(string Name, decimal Price) : IRequest<ProductDto>;

public record ListProductsQuery(bool? LowStock) : IRequest<IReadOnlyList<ProductDto>>;

public record StockChangeCommand(long ProductId, int Qty) : IRequest<ProductDto>;

public record StockInCommand(long ProductId, int Qty) : IRequest<ProductDto>;

public record StockOutCommand(long ProductId, int Qty) : IRequest<ProductDto>;

public record StockCheckCommand(long ProductId, int Qty) : IRequest<ProductDto>;

public record DeviceHeartbeatResult(long DeviceId, string Status, DateTime At);

public record DeviceHeartbeatCommand(long DeviceId) : IRequest<DeviceHeartbeatResult>;

public record DeviceVerifyCommand(long DeviceId, string Method, string Credential) : IRequest<CheckinResultDto>;

public record DeviceEventCommand(long DeviceId, string Direction, string? Method, string? Credential, long? CheckinId) : IRequest<DeviceEventResult>;

public record DeviceEventResult(bool Accepted, long? CheckinId, bool OpenGate);

public record FaceItemDto(long MemberId, string Name, DateTime UpdatedAt);

public record FaceSyncQuery(DateTime? Since) : IRequest<IReadOnlyList<FaceItemDto>>;

public sealed class CreateLockerCommandValidator : AbstractValidator<CreateLockerCommand>
{
    public CreateLockerCommandValidator() => RuleFor(x => x.No).NotEmpty().MaximumLength(20).WithMessage("柜号不能为空");
}

public sealed class RentLockerCommandValidator : AbstractValidator<RentLockerCommand>
{
    public RentLockerCommandValidator()
    {
        RuleFor(x => x.LockerId).GreaterThan(0);
        RuleFor(x => x.MemberId).GreaterThan(0).WithMessage("请选择会员");
    }
}

public sealed class AssignLockerCommandValidator : AbstractValidator<AssignLockerCommand>
{
    public AssignLockerCommandValidator() => RuleFor(x => x.MemberId).GreaterThan(0).WithMessage("请选择会员");
}

public sealed class CreateVenueCommandValidator : AbstractValidator<CreateVenueCommand>
{
    public CreateVenueCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("场地名称不能为空");
        RuleFor(x => x.HourlyPrice).GreaterThanOrEqualTo(0).WithMessage("小时价格不能为负");
    }
}

public sealed class CreateVenueBookingCommandValidator : AbstractValidator<CreateVenueBookingCommand>
{
    public CreateVenueBookingCommandValidator()
    {
        RuleFor(x => x.VenueId).GreaterThan(0);
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写开始时间");
        RuleFor(x => x.EndAt).Must((command, end) => end > command.StartAt).WithMessage("结束时间必须晚于开始时间");
        RuleForEach(x => x.Payments).ChildRules(line =>
        {
            line.RuleFor(item => item.Channel).Must(channel => PayChannels.All.Contains(channel)).WithMessage("支付渠道无效");
            line.RuleFor(item => item.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class CreateDeviceCommandValidator : AbstractValidator<CreateDeviceCommand>
{
    public CreateDeviceCommandValidator()
    {
        RuleFor(x => x.Type).Must(type => DeviceTypes.All.Contains(type)).WithMessage("设备类型无效");
        RuleFor(x => x.Brand).MaximumLength(50);
        RuleFor(x => x.Ip).MaximumLength(50);
        RuleFor(x => x.Port).InclusiveBetween(1, 65535).When(x => x.Port is not null).WithMessage("端口无效");
    }
}

public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("商品名称不能为空");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("单价不能为负");
    }
}

public sealed class StockInCommandValidator : AbstractValidator<StockInCommand>
{
    public StockInCommandValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Qty).GreaterThan(0).WithMessage("数量必须大于 0");
    }
}

public sealed class StockOutCommandValidator : AbstractValidator<StockOutCommand>
{
    public StockOutCommandValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Qty).GreaterThan(0).WithMessage("数量必须大于 0");
    }
}

public sealed class StockCheckCommandValidator : AbstractValidator<StockCheckCommand>
{
    public StockCheckCommandValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Qty).GreaterThanOrEqualTo(0).WithMessage("盘点数量不能为负");
    }
}

public sealed class DeviceVerifyCommandValidator : AbstractValidator<DeviceVerifyCommand>
{
    public DeviceVerifyCommandValidator()
    {
        RuleFor(x => x.Method).Must(method => CheckinMethods.All.Contains(method)).WithMessage("签到方式无效");
        RuleFor(x => x.Credential).NotEmpty().WithMessage("凭证不能为空");
    }
}

public sealed class DeviceEventCommandValidator : AbstractValidator<DeviceEventCommand>
{
    public DeviceEventCommandValidator()
    {
        RuleFor(x => x.Direction).Must(direction => direction is "in" or "out").WithMessage("进出方向无效");
        RuleFor(x => x.Method).Must(method => string.IsNullOrWhiteSpace(method) || CheckinMethods.All.Contains(method)).WithMessage("签到方式无效");
    }
}

public sealed class ListLockersHandler : IRequestHandler<ListLockersQuery, IReadOnlyList<LockerDto>>
{
    private readonly IGymDbContext _db;
    public ListLockersHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<LockerDto>> Handle(ListLockersQuery request, CancellationToken cancellationToken)
    {
        var lockers = await _db.Lockers.AsNoTracking().OrderBy(item => item.No).ToListAsync(cancellationToken);
        var rentals = await _db.LockerRentals.AsNoTracking().Where(item => item.EndAt == null).ToListAsync(cancellationToken);
        var names = await OpsMaps.MemberNames(_db, rentals.Select(item => item.MemberId), cancellationToken);
        return lockers.Select(locker =>
        {
            var rental = rentals.FirstOrDefault(item => item.LockerId == locker.Id);
            return new LockerDto(
                locker.Id,
                locker.No,
                locker.Status,
                rental?.Id,
                rental?.MemberId,
                rental is null ? null : names.GetValueOrDefault(rental.MemberId),
                rental?.StartAt);
        }).ToList();
    }
}

public sealed class CreateLockerHandler : IRequestHandler<CreateLockerCommand, LockerDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateLockerHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LockerDto> Handle(CreateLockerCommand request, CancellationToken cancellationToken)
    {
        var no = request.No.Trim();
        if (await _db.Lockers.AnyAsync(item => item.No == no, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "柜号已存在");
        var locker = new Locker
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            No = no,
            Status = LockerStatuses.Idle,
            CreatedBy = _tenant.UserId
        };
        _db.Lockers.Add(locker);
        await _db.SaveChangesAsync(cancellationToken);
        return new LockerDto(locker.Id, locker.No, locker.Status, null, null, null, null);
    }
}

public sealed class ListLockerRentalsHandler : IRequestHandler<ListLockerRentalsQuery, IReadOnlyList<LockerRentalDto>>
{
    private readonly IGymDbContext _db;
    public ListLockerRentalsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<LockerRentalDto>> Handle(ListLockerRentalsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.LockerRentals.AsNoTracking().AsQueryable();
        if (request.LockerId is not null)
            query = query.Where(item => item.LockerId == request.LockerId);
        if (request.MemberId is not null)
            query = query.Where(item => item.MemberId == request.MemberId);
        var rows = await query.OrderByDescending(item => item.StartAt).Take(200).ToListAsync(cancellationToken);
        var lockers = await _db.Lockers.AsNoTracking().Where(item => rows.Select(row => row.LockerId).Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.No, cancellationToken);
        var names = await OpsMaps.MemberNames(_db, rows.Select(item => item.MemberId), cancellationToken);
        return rows.Select(item => new LockerRentalDto(item.Id, item.LockerId, lockers.GetValueOrDefault(item.LockerId, ""), item.MemberId, names.GetValueOrDefault(item.MemberId, ""), item.StartAt, item.EndAt)).ToList();
    }
}

public sealed class RentLockerHandler : IRequestHandler<RentLockerCommand, LockerRentalDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public RentLockerHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<LockerRentalDto> Handle(RentLockerCommand request, CancellationToken cancellationToken)
    {
        var locker = await _db.Lockers.FirstOrDefaultAsync(item => item.Id == request.LockerId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "储物柜不存在");
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        if (locker.Status != LockerStatuses.Idle)
            throw new BusinessException(ErrorCodes.Conflict, "储物柜不可分配");
        var now = _time.GetUtcNow().UtcDateTime;
        var rental = new LockerRental
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            LockerId = locker.Id,
            MemberId = member.Id,
            StartAt = now,
            CreatedBy = _tenant.UserId
        };
        locker.Status = LockerStatuses.Occupied;
        _db.LockerRentals.Add(rental);
        await _db.SaveChangesAsync(cancellationToken);
        return new LockerRentalDto(rental.Id, locker.Id, locker.No, member.Id, member.Name, rental.StartAt, null);
    }
}

public sealed class AssignLockerHandler : IRequestHandler<AssignLockerCommand, LockerRentalDto>
{
    private readonly IGymDbContext _db;
    private readonly ISender _sender;
    public AssignLockerHandler(IGymDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<LockerRentalDto> Handle(AssignLockerCommand request, CancellationToken cancellationToken)
    {
        var locker = await _db.Lockers.AsNoTracking()
            .Where(item => item.Status == LockerStatuses.Idle)
            .OrderBy(item => item.No)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Conflict, "没有空闲储物柜");
        return await _sender.Send(new RentLockerCommand(locker.Id, request.MemberId), cancellationToken);
    }
}

public sealed class ReleaseLockerHandler : IRequestHandler<ReleaseLockerCommand, LockerRentalDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public ReleaseLockerHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<LockerRentalDto> Handle(ReleaseLockerCommand request, CancellationToken cancellationToken)
    {
        var rental = await _db.LockerRentals.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "租用记录不存在");
        if (rental.EndAt is not null)
            throw new BusinessException(ErrorCodes.Conflict, "储物柜已归还");
        var locker = await _db.Lockers.FirstAsync(item => item.Id == rental.LockerId, cancellationToken);
        var memberName = await _db.Members.AsNoTracking().Where(item => item.Id == rental.MemberId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "";
        rental.EndAt = _time.GetUtcNow().UtcDateTime;
        locker.Status = LockerStatuses.Idle;
        await _db.SaveChangesAsync(cancellationToken);
        return new LockerRentalDto(rental.Id, locker.Id, locker.No, rental.MemberId, memberName, rental.StartAt, rental.EndAt);
    }
}

public sealed class ListVenuesHandler : IRequestHandler<ListVenuesQuery, IReadOnlyList<VenueDto>>
{
    private readonly IGymDbContext _db;
    public ListVenuesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<VenueDto>> Handle(ListVenuesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Venues.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken);
        return rows.Select(item => new VenueDto(item.Id, item.Name, OpsMaps.Hourly(item.PriceRule))).ToList();
    }
}

public sealed class CreateVenueHandler : IRequestHandler<CreateVenueCommand, VenueDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateVenueHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<VenueDto> Handle(CreateVenueCommand request, CancellationToken cancellationToken)
    {
        var hourly = FinanceRules.Round(request.HourlyPrice);
        var venue = new Venue
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            PriceRule = OpsMaps.PriceRule(hourly),
            CreatedBy = _tenant.UserId
        };
        _db.Venues.Add(venue);
        await _db.SaveChangesAsync(cancellationToken);
        return new VenueDto(venue.Id, venue.Name, hourly);
    }
}

public sealed class ListVenueBookingsHandler : IRequestHandler<ListVenueBookingsQuery, IReadOnlyList<VenueBookingDto>>
{
    private readonly IGymDbContext _db;
    public ListVenueBookingsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<VenueBookingDto>> Handle(ListVenueBookingsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.VenueBookings.AsNoTracking().AsQueryable();
        if (request.VenueId is not null)
            query = query.Where(item => item.VenueId == request.VenueId);
        if (request.From is DateTime from)
            query = query.Where(item => item.StartAt >= OpsMaps.AsUtc(from));
        if (request.To is DateTime to)
            query = query.Where(item => item.StartAt < OpsMaps.AsUtc(to));
        var rows = await query.OrderBy(item => item.StartAt).Take(200).ToListAsync(cancellationToken);
        var venues = await _db.Venues.AsNoTracking().Where(item => rows.Select(row => row.VenueId).Contains(item.Id)).ToListAsync(cancellationToken);
        var venueMap = venues.ToDictionary(item => item.Id);
        var names = await OpsMaps.MemberNames(_db, rows.Select(item => item.MemberId ?? 0).Where(id => id > 0), cancellationToken);
        return rows.Select(item => OpsMaps.Booking(item, venueMap.GetValueOrDefault(item.VenueId), item.MemberId is long memberId ? names.GetValueOrDefault(memberId) : null)).ToList();
    }
}

public sealed class CreateVenueBookingHandler : IRequestHandler<CreateVenueBookingCommand, CreateVenueBookingResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public CreateVenueBookingHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CreateVenueBookingResult> Handle(CreateVenueBookingCommand request, CancellationToken cancellationToken)
    {
        var venue = await _db.Venues.FirstOrDefaultAsync(item => item.Id == request.VenueId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "场地不存在");
        string? memberName = null;
        if (request.MemberId is long memberId)
        {
            memberName = await _db.Members.AsNoTracking().Where(item => item.Id == memberId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken);
            if (memberName is null)
                throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        }

        var start = OpsMaps.AsUtc(request.StartAt);
        var end = OpsMaps.AsUtc(request.EndAt);
        var overlap = await _db.VenueBookings.AnyAsync(
            item => item.VenueId == venue.Id && item.Status == "booked" && item.StartAt < end && item.EndAt > start,
            cancellationToken);
        if (overlap)
            throw new BusinessException(ErrorCodes.Conflict, "该时段已被预订");

        var hourly = OpsMaps.Hourly(venue.PriceRule);
        var amount = FinanceRules.Round((decimal)(end - start).TotalHours * hourly);
        var paymentLines = request.Payments ?? [];
        var paid = FinanceRules.Round(paymentLines.Sum(item => item.Amount));
        if (amount > 0 && paid != amount)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额与场地费用不一致");
        if (amount == 0 && paid > 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "该场地当前不收费");

        var now = _time.GetUtcNow().UtcDateTime;
        long? orderId = null;
        if (amount > 0)
        {
            await OrderMoney.EnsureMember(_db, request.MemberId, paymentLines, cancellationToken);
            var payments = await OrderMoney.CreatePayments(_db, _tenant, request.MemberId, paymentLines, now, cancellationToken);
            var order = new Order
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                OrderNo = OrderMaps.NewNumber(now),
                MemberId = request.MemberId,
                OrderType = "venue",
                TotalAmount = amount,
                DiscountAmount = 0,
                PaidAmount = amount,
                Status = Statuses.Paid,
                CreatedBy = _tenant.UserId
            };
            order.Items.Add(new OrderItem
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                ItemType = "venue",
                ItemId = venue.Id,
                Qty = 1,
                Price = amount,
                Amount = amount,
                CreatedBy = _tenant.UserId
            });
            order.Payments = payments;
            _db.Orders.Add(order);
            await _db.SaveChangesAsync(cancellationToken);
            orderId = order.Id;
        }

        var booking = new VenueBooking
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            VenueId = venue.Id,
            MemberId = request.MemberId,
            StartAt = start,
            EndAt = end,
            Status = "booked",
            CreatedBy = _tenant.UserId
        };
        _db.VenueBookings.Add(booking);
        await _db.SaveChangesAsync(cancellationToken);
        return new CreateVenueBookingResult(OpsMaps.Booking(booking, venue, memberName, amount), orderId);
    }
}

public sealed class CancelVenueBookingHandler : IRequestHandler<CancelVenueBookingCommand, VenueBookingDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public CancelVenueBookingHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<VenueBookingDto> Handle(CancelVenueBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _db.VenueBookings.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "预订不存在");
        if (booking.Status != "booked")
            throw new BusinessException(ErrorCodes.Conflict, "预订已取消");
        if (booking.StartAt <= _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.Conflict, "已开始的预订不能取消");
        booking.Status = "cancelled";
        var venue = await _db.Venues.AsNoTracking().FirstAsync(item => item.Id == booking.VenueId, cancellationToken);
        string? memberName = null;
        if (booking.MemberId is long memberId)
            memberName = await _db.Members.AsNoTracking().Where(item => item.Id == memberId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return OpsMaps.Booking(booking, venue, memberName);
    }
}

public sealed class ListDevicesHandler : IRequestHandler<ListDevicesQuery, IReadOnlyList<DeviceDto>>
{
    private readonly IGymDbContext _db;
    public ListDevicesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<DeviceDto>> Handle(ListDevicesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Devices.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(item => OpsMaps.Device(item, includeSecret: false)).ToList();
    }
}

public sealed class CreateDeviceHandler : IRequestHandler<CreateDeviceCommand, DeviceDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateDeviceHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<DeviceDto> Handle(CreateDeviceCommand request, CancellationToken cancellationToken)
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var device = new Device
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Type = request.Type,
            Brand = string.IsNullOrWhiteSpace(request.Brand) ? null : request.Brand.Trim(),
            Ip = string.IsNullOrWhiteSpace(request.Ip) ? null : request.Ip.Trim(),
            Port = request.Port,
            Secret = secret,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.Devices.Add(device);
        await _db.SaveChangesAsync(cancellationToken);
        return OpsMaps.Device(device, includeSecret: true);
    }
}

public sealed class OpenDeviceHandler : IRequestHandler<OpenDeviceCommand, DeviceCommandResult>
{
    private readonly IGymDbContext _db;
    private readonly IDeviceAdapter _adapter;
    private readonly IDeviceNotifier _notifier;
    private readonly TimeProvider _time;
    public OpenDeviceHandler(IGymDbContext db, IDeviceAdapter adapter, IDeviceNotifier notifier, TimeProvider time)
    {
        _db = db;
        _adapter = adapter;
        _notifier = notifier;
        _time = time;
    }

    public async Task<DeviceCommandResult> Handle(OpenDeviceCommand request, CancellationToken cancellationToken)
    {
        var device = await OpsMaps.RequireDevice(_db, request.Id, cancellationToken);
        if (device.Status == Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "设备已停用");
        var at = _time.GetUtcNow().UtcDateTime;
        await _adapter.OpenGateAsync(device.Id, cancellationToken);
        await _notifier.OpenGateAsync(device.Id, at, cancellationToken);
        return new DeviceCommandResult(device.Id, true, at);
    }
}

public sealed class SyncDeviceFacesHandler : IRequestHandler<SyncDeviceFacesCommand, DeviceCommandResult>
{
    private readonly IGymDbContext _db;
    private readonly IDeviceNotifier _notifier;
    private readonly TimeProvider _time;
    public SyncDeviceFacesHandler(IGymDbContext db, IDeviceNotifier notifier, TimeProvider time)
    {
        _db = db;
        _notifier = notifier;
        _time = time;
    }

    public async Task<DeviceCommandResult> Handle(SyncDeviceFacesCommand request, CancellationToken cancellationToken)
    {
        var device = await OpsMaps.RequireDevice(_db, request.Id, cancellationToken);
        var at = _time.GetUtcNow().UtcDateTime;
        await _notifier.SyncFacesAsync(device.Id, at, cancellationToken);
        return new DeviceCommandResult(device.Id, true, at);
    }
}

public sealed class ListProductsHandler : IRequestHandler<ListProductsQuery, IReadOnlyList<ProductDto>>
{
    private readonly IGymDbContext _db;
    public ListProductsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ProductDto>> Handle(ListProductsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.Products.AsNoTracking().AsQueryable();
        if (request.LowStock == true)
            query = query.Where(item => item.Stock <= OpsMaps.LowStockAt);
        var rows = await query.OrderBy(item => item.Name).ToListAsync(cancellationToken);
        return rows.Select(OpsMaps.Product).ToList();
    }
}

public sealed class CreateProductHandler : IRequestHandler<CreateProductCommand, ProductDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateProductHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ProductDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var product = new Product
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Price = FinanceRules.Round(request.Price),
            Stock = 0,
            CreatedBy = _tenant.UserId
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);
        return OpsMaps.Product(product);
    }
}

public sealed class StockInHandler : IRequestHandler<StockInCommand, ProductDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public StockInHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public Task<ProductDto> Handle(StockInCommand request, CancellationToken cancellationToken) =>
        OpsMaps.ChangeStock(_db, _tenant, request.ProductId, request.Qty, StockChangeTypes.In, cancellationToken);
}

public sealed class StockOutHandler : IRequestHandler<StockOutCommand, ProductDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public StockOutHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public Task<ProductDto> Handle(StockOutCommand request, CancellationToken cancellationToken) =>
        OpsMaps.ChangeStock(_db, _tenant, request.ProductId, -request.Qty, StockChangeTypes.Out, cancellationToken);
}

public sealed class StockCheckHandler : IRequestHandler<StockCheckCommand, ProductDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public StockCheckHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ProductDto> Handle(StockCheckCommand request, CancellationToken cancellationToken)
    {
        var product = await OpsMaps.RequireProduct(_db, request.ProductId, cancellationToken);
        var delta = request.Qty - product.Stock;
        return await OpsMaps.ChangeStock(_db, _tenant, product.Id, delta, StockChangeTypes.Check, cancellationToken);
    }
}

public sealed class DeviceHeartbeatHandler : IRequestHandler<DeviceHeartbeatCommand, DeviceHeartbeatResult>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public DeviceHeartbeatHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<DeviceHeartbeatResult> Handle(DeviceHeartbeatCommand request, CancellationToken cancellationToken)
    {
        var device = await OpsMaps.RequireDevice(_db, request.DeviceId, cancellationToken);
        device.Status = "online";
        var at = _time.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return new DeviceHeartbeatResult(device.Id, device.Status, at);
    }
}

public sealed class DeviceVerifyHandler : IRequestHandler<DeviceVerifyCommand, CheckinResultDto>
{
    private readonly ISender _sender;
    private readonly IDeviceNotifier _notifier;
    private readonly TimeProvider _time;
    public DeviceVerifyHandler(ISender sender, IDeviceNotifier notifier, TimeProvider time)
    {
        _sender = sender;
        _notifier = notifier;
        _time = time;
    }

    public async Task<CheckinResultDto> Handle(DeviceVerifyCommand request, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new CheckinCommand(request.Method, request.Credential, request.DeviceId), cancellationToken);
        if (result.OpenGate)
            await _notifier.OpenGateAsync(request.DeviceId, _time.GetUtcNow().UtcDateTime, cancellationToken);
        return result;
    }
}

public sealed class DeviceEventHandler : IRequestHandler<DeviceEventCommand, DeviceEventResult>
{
    private readonly IGymDbContext _db;
    private readonly ISender _sender;
    private readonly TimeProvider _time;
    public DeviceEventHandler(IGymDbContext db, ISender sender, TimeProvider time)
    {
        _db = db;
        _sender = sender;
        _time = time;
    }

    public async Task<DeviceEventResult> Handle(DeviceEventCommand request, CancellationToken cancellationToken)
    {
        if (request.Direction == "in")
        {
            if (string.IsNullOrWhiteSpace(request.Method) || string.IsNullOrWhiteSpace(request.Credential))
                throw new BusinessException(ErrorCodes.ValidationFailed, "入场需要凭证");
            var result = await _sender.Send(new DeviceVerifyCommand(request.DeviceId, request.Method, request.Credential), cancellationToken);
            return new DeviceEventResult(true, result.CheckinId, result.OpenGate);
        }

        var checkin = request.CheckinId is long checkinId
            ? await _db.Checkins.FirstOrDefaultAsync(item => item.Id == checkinId, cancellationToken)
            : await FindOpenCheckin(request, cancellationToken);
        if (checkin is null)
            throw new BusinessException(ErrorCodes.CheckinNotFound, "签到记录不存在");
        checkin.CheckoutAt ??= _time.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return new DeviceEventResult(true, checkin.Id, false);
    }

    private async Task<Checkin?> FindOpenCheckin(DeviceEventCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Method) || string.IsNullOrWhiteSpace(request.Credential))
            return null;
        long? memberId = request.Method switch
        {
            CheckinMethods.Qrcode => await _db.Members.Where(item => item.QrCode == request.Credential).Select(item => (long?)item.Id).FirstOrDefaultAsync(cancellationToken),
            CheckinMethods.Card => await _db.MemberCards.Where(item => item.CardNo == request.Credential).Select(item => (long?)item.MemberId).FirstOrDefaultAsync(cancellationToken),
            CheckinMethods.Face when long.TryParse(request.Credential, out var id) => id,
            _ => null
        };
        if (memberId is null)
            return null;
        return await _db.Checkins.Where(item => item.MemberId == memberId && item.CheckoutAt == null)
            .OrderByDescending(item => item.CheckinAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

public sealed class FaceSyncHandler : IRequestHandler<FaceSyncQuery, IReadOnlyList<FaceItemDto>>
{
    private readonly IGymDbContext _db;
    public FaceSyncHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<FaceItemDto>> Handle(FaceSyncQuery request, CancellationToken cancellationToken)
    {
        var query = _db.Members.AsNoTracking().AsQueryable();
        if (request.Since is DateTime since)
        {
            var moment = OpsMaps.AsUtc(since);
            query = query.Where(item => (item.UpdatedAt ?? item.CreatedAt) > moment);
        }

        var rows = await query.OrderBy(item => item.UpdatedAt ?? item.CreatedAt).Take(200).ToListAsync(cancellationToken);
        return rows.Select(item => new FaceItemDto(item.Id, item.Name, item.UpdatedAt ?? item.CreatedAt)).ToList();
    }
}

internal static class OpsMaps
{
    public const int LowStockAt = 5;

    public static string PriceRule(decimal hourly) =>
        JsonSerializer.Serialize(new { hourly }, JsonDefaults.Options);

    public static decimal Hourly(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("hourly", out var value) && value.TryGetDecimal(out var hourly))
                return hourly;
        }
        catch (JsonException)
        {
        }

        return 0;
    }

    public static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static async Task<Dictionary<long, string>> MemberNames(IGymDbContext db, IEnumerable<long> memberIds, CancellationToken cancellationToken)
    {
        var ids = memberIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, string>();
        return await db.Members.AsNoTracking().Where(item => ids.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    public static VenueBookingDto Booking(VenueBooking booking, Venue? venue, string? memberName, decimal? amount = null)
    {
        var hourly = Hourly(venue?.PriceRule);
        var fee = amount ?? FinanceRules.Round((decimal)(booking.EndAt - booking.StartAt).TotalHours * hourly);
        return new VenueBookingDto(booking.Id, booking.VenueId, venue?.Name ?? "", booking.MemberId, memberName, booking.StartAt, booking.EndAt, booking.Status, fee);
    }

    public static DeviceDto Device(Device device, bool includeSecret) => new(
        device.Id,
        device.Type,
        device.Brand,
        device.Ip,
        device.Port,
        device.Status,
        !string.IsNullOrWhiteSpace(device.Secret),
        includeSecret ? device.Secret : null);

    public static ProductDto Product(Product product) =>
        new(product.Id, product.Name, product.Price, product.Stock, product.Stock <= LowStockAt);

    public static async Task<Device> RequireDevice(IGymDbContext db, long id, CancellationToken cancellationToken) =>
        await db.Devices.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "设备不存在");

    public static async Task<Product> RequireProduct(IGymDbContext db, long id, CancellationToken cancellationToken) =>
        await db.Products.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
        ?? throw new BusinessException(ErrorCodes.NotFound, "商品不存在");

    public static async Task<ProductDto> ChangeStock(IGymDbContext db, ITenantContext tenant, long productId, int delta, string type, CancellationToken cancellationToken)
    {
        var product = await RequireProduct(db, productId, cancellationToken);
        var next = product.Stock + delta;
        if (next < 0)
            throw new BusinessException(ErrorCodes.Conflict, "库存不足");
        product.Stock = next;
        db.StockLedgers.Add(new StockLedger
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            ProductId = product.Id,
            Change = delta,
            Type = type,
            CreatedBy = tenant.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return Product(product);
    }
}
