using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Operations;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Contracts;

public record ContractTemplateDto(long Id, string Name, string? Content, string Status);

public record CreateContractTemplateCommand(string Name, string Content) : IRequest<ContractTemplateDto>;

public record ListContractTemplatesQuery : IRequest<IReadOnlyList<ContractTemplateDto>>;

public record ContractDto(
    long Id,
    long MemberId,
    string MemberName,
    long? TemplateId,
    string? TemplateName,
    string? Content,
    string? FileUrl,
    DateTime? SignedAt,
    string Status);

public record CreateContractCommand(long MemberId, long TemplateId) : IRequest<ContractDto>;

public record ListContractsQuery : IRequest<IReadOnlyList<ContractDto>>;

public record GetContractQuery(long Id) : IRequest<ContractDto>;

public record SignContractCommand(long Id) : IRequest<ContractDto>;

public sealed class CreateContractTemplateCommandValidator : AbstractValidator<CreateContractTemplateCommand>
{
    public CreateContractTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("模板名称不能为空");
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000).WithMessage("合同正文不能为空");
    }
}

public sealed class CreateContractCommandValidator : AbstractValidator<CreateContractCommand>
{
    public CreateContractCommandValidator()
    {
        RuleFor(x => x.MemberId).GreaterThan(0).WithMessage("请选择会员");
        RuleFor(x => x.TemplateId).GreaterThan(0).WithMessage("请选择合同模板");
    }
}

public sealed class GetContractQueryValidator : AbstractValidator<GetContractQuery>
{
    public GetContractQueryValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class SignContractCommandValidator : AbstractValidator<SignContractCommand>
{
    public SignContractCommandValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class ListContractTemplatesHandler : IRequestHandler<ListContractTemplatesQuery, IReadOnlyList<ContractTemplateDto>>
{
    private readonly IGymDbContext _db;
    public ListContractTemplatesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ContractTemplateDto>> Handle(ListContractTemplatesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.ContractTemplates.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(ContractMaps.Template).ToList();
    }
}

public sealed class CreateContractTemplateHandler : IRequestHandler<CreateContractTemplateCommand, ContractTemplateDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateContractTemplateHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ContractTemplateDto> Handle(CreateContractTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = new ContractTemplate
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Content = request.Content.Trim(),
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.ContractTemplates.Add(template);
        await _db.SaveChangesAsync(cancellationToken);
        return ContractMaps.Template(template);
    }
}

public sealed class ListContractsHandler : IRequestHandler<ListContractsQuery, IReadOnlyList<ContractDto>>
{
    private readonly IGymDbContext _db;
    public ListContractsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<ContractDto>> Handle(ListContractsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Contracts.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return await ContractMaps.Project(_db, rows, includeContent: false, cancellationToken);
    }
}

public sealed class CreateContractHandler : IRequestHandler<CreateContractCommand, ContractDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateContractHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ContractDto> Handle(CreateContractCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "会员不存在");
        var template = await _db.ContractTemplates.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.TemplateId && item.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "合同模板不存在");
        var contract = new Contract
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberId = member.Id,
            TemplateId = template.Id,
            Status = "draft",
            CreatedBy = _tenant.UserId
        };
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync(cancellationToken);
        return new ContractDto(contract.Id, member.Id, member.Name, template.Id, template.Name, null, null, null, contract.Status);
    }
}

public sealed class GetContractHandler : IRequestHandler<GetContractQuery, ContractDto>
{
    private readonly IGymDbContext _db;
    public GetContractHandler(IGymDbContext db) => _db = db;

    public async Task<ContractDto> Handle(GetContractQuery request, CancellationToken cancellationToken)
    {
        var contract = await _db.Contracts.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "合同不存在");
        var rows = await ContractMaps.Project(_db, [contract], includeContent: true, cancellationToken);
        return rows[0];
    }
}

public sealed class SignContractHandler : IRequestHandler<SignContractCommand, ContractDto>
{
    private readonly IGymDbContext _db;
    private readonly IContractSigner _signer;
    private readonly TimeProvider _time;

    public SignContractHandler(IGymDbContext db, IContractSigner signer, TimeProvider time)
    {
        _db = db;
        _signer = signer;
        _time = time;
    }

    public async Task<ContractDto> Handle(SignContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await _db.Contracts.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "合同不存在");
        if (contract.Status == "signed")
            throw new BusinessException(ErrorCodes.Conflict, "合同已签署");
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == contract.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "会员不存在");
        var template = contract.TemplateId is long templateId
            ? await _db.ContractTemplates.AsNoTracking().FirstOrDefaultAsync(item => item.Id == templateId, cancellationToken)
            : null;
        var url = await _signer.SignAsync(contract.Id, member.Name, template?.Content ?? "", cancellationToken);
        contract.FileUrl = url;
        contract.SignedAt = _time.GetUtcNow().UtcDateTime;
        contract.Status = "signed";
        await _db.SaveChangesAsync(cancellationToken);
        var rows = await ContractMaps.Project(_db, [contract], includeContent: true, cancellationToken);
        return rows[0];
    }
}

internal static class ContractMaps
{
    public static ContractTemplateDto Template(ContractTemplate template) =>
        new(template.Id, template.Name, template.Content, template.Status);

    public static async Task<IReadOnlyList<ContractDto>> Project(IGymDbContext db, IReadOnlyList<Contract> rows, bool includeContent, CancellationToken cancellationToken)
    {
        var memberIds = rows.Select(item => item.MemberId).Distinct().ToList();
        var templateIds = rows.Where(item => item.TemplateId != null).Select(item => item.TemplateId!.Value).Distinct().ToList();
        var members = await db.Members.AsNoTracking().Where(item => memberIds.Contains(item.Id)).ToListAsync(cancellationToken);
        var templates = await db.ContractTemplates.AsNoTracking().Where(item => templateIds.Contains(item.Id)).ToListAsync(cancellationToken);
        return rows.Select(item =>
        {
            var template = templates.FirstOrDefault(row => row.Id == item.TemplateId);
            return new ContractDto(
                item.Id,
                item.MemberId,
                members.FirstOrDefault(row => row.Id == item.MemberId)?.Name ?? "",
                item.TemplateId,
                template?.Name,
                includeContent ? template?.Content : null,
                item.FileUrl,
                item.SignedAt,
                item.Status);
        }).ToList();
    }
}
