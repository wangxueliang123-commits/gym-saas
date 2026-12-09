using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Finance;

public record InvoiceDto(
    long Id,
    long? OrderId,
    long? MemberId,
    string Title,
    string? TaxNo,
    decimal Amount,
    string Kind,
    string Status,
    string? InvoiceNo,
    string? Remark,
    DateTime? IssuedAt,
    DateTime CreatedAt);

public record ListInvoicesQuery(string? Status, int Page, int PageSize) : IRequest<PagedResult<InvoiceDto>>;

public record CreateInvoiceCommand(long? OrderId, long? MemberId, string Title, string? TaxNo, decimal Amount, string Kind, string? Remark) : IRequest<InvoiceDto>;

public record UpdateInvoiceStatusCommand(long Id, string Status, string? InvoiceNo, string? Remark) : IRequest<InvoiceDto>;

public sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(100).WithMessage("发票抬头不能为空");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("开票金额必须大于 0");
        RuleFor(x => x.Kind).Must(kind => kind is "personal" or "company").WithMessage("发票类型无效");
        RuleFor(x => x.TaxNo).NotEmpty().When(x => x.Kind == "company").WithMessage("企业发票需要纳税人识别号");
        RuleFor(x => x.TaxNo).MaximumLength(40);
        RuleFor(x => x.Remark).MaximumLength(200);
    }
}

public sealed class UpdateInvoiceStatusCommandValidator : AbstractValidator<UpdateInvoiceStatusCommand>
{
    public UpdateInvoiceStatusCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Status).Must(status => status is InvoiceStatuses.Issued or InvoiceStatuses.Rejected).WithMessage("开票状态无效");
        RuleFor(x => x.InvoiceNo).NotEmpty().When(x => x.Status == InvoiceStatuses.Issued).WithMessage("请填写发票号码");
        RuleFor(x => x.InvoiceNo).MaximumLength(40);
    }
}

public sealed class ListInvoicesHandler : IRequestHandler<ListInvoicesQuery, PagedResult<InvoiceDto>>
{
    private readonly IGymDbContext _db;
    public ListInvoicesHandler(IGymDbContext db) => _db = db;

    public async Task<PagedResult<InvoiceDto>> Handle(ListInvoicesQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var query = _db.Invoices.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<InvoiceDto> { Items = rows.Select(Map).ToList(), Total = total, Page = page, PageSize = pageSize };
    }

    internal static InvoiceDto Map(Invoice item) => new(
        item.Id, item.OrderId, item.MemberId, item.Title, item.TaxNo, item.Amount, item.Kind,
        item.Status, item.InvoiceNo, item.Remark, item.IssuedAt, item.CreatedAt);
}

public sealed class CreateInvoiceHandler : IRequestHandler<CreateInvoiceCommand, InvoiceDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateInvoiceHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<InvoiceDto> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        if (request.OrderId is long orderId && !await _db.Orders.AnyAsync(item => item.Id == orderId, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        if (request.MemberId is long memberId && !await _db.Members.AnyAsync(item => item.Id == memberId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var invoice = new Invoice
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            OrderId = request.OrderId,
            MemberId = request.MemberId,
            Title = request.Title.Trim(),
            TaxNo = string.IsNullOrWhiteSpace(request.TaxNo) ? null : request.TaxNo.Trim(),
            Amount = FinanceRules.Round(request.Amount),
            Kind = request.Kind,
            Status = InvoiceStatuses.Pending,
            Remark = request.Remark,
            CreatedBy = _tenant.UserId
        };
        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync(cancellationToken);
        return ListInvoicesHandler.Map(invoice);
    }
}

public sealed class UpdateInvoiceStatusHandler : IRequestHandler<UpdateInvoiceStatusCommand, InvoiceDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public UpdateInvoiceStatusHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<InvoiceDto> Handle(UpdateInvoiceStatusCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _db.Invoices.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "发票申请不存在");
        if (invoice.Status != InvoiceStatuses.Pending)
            throw new BusinessException(ErrorCodes.Conflict, "发票申请已处理");
        invoice.Status = request.Status;
        invoice.InvoiceNo = string.IsNullOrWhiteSpace(request.InvoiceNo) ? null : request.InvoiceNo.Trim();
        if (!string.IsNullOrWhiteSpace(request.Remark))
            invoice.Remark = request.Remark.Trim();
        if (request.Status == InvoiceStatuses.Issued)
            invoice.IssuedAt = _time.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return ListInvoicesHandler.Map(invoice);
    }
}
