using System.Security.Cryptography;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Finance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public record AuditLogDto(long Id, long? UserId, string Action, string Entity, long? EntityId, string? Data, string? Ip, DateTime At);

public record ListAuditLogsQuery(string? Entity, string? Action, DateTime? From, DateTime? To, int Page, int PageSize) : IRequest<PagedResult<AuditLogDto>>;

public record UploadTokenDto(string Token, string UploadUrl, string FileUrl, DateTime ExpireAt);

public record CreateUploadTokenCommand(string FileName, string? ContentType) : IRequest<UploadTokenDto>;

public sealed class CreateUploadTokenCommandValidator : AbstractValidator<CreateUploadTokenCommand>
{
    public CreateUploadTokenCommandValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(200).WithMessage("文件名不能为空");
        RuleFor(x => x.FileName).Must(name => name is not null && !name.Contains('/') && !name.Contains('\\') && !name.Contains("..")).WithMessage("文件名无效");
        RuleFor(x => x.ContentType).MaximumLength(100);
    }
}

public sealed class ListAuditLogsHandler : IRequestHandler<ListAuditLogsQuery, PagedResult<AuditLogDto>>
{
    private readonly IGymDbContext _db;
    public ListAuditLogsHandler(IGymDbContext db) => _db = db;

    public async Task<PagedResult<AuditLogDto>> Handle(ListAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, 100);
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Entity))
        {
            var entity = request.Entity.Trim();
            query = query.Where(item => item.Entity == entity);
        }

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = request.Action.Trim();
            query = query.Where(item => item.Action == action);
        }

        if (request.From is DateTime from && from != default)
            query = query.Where(item => item.At >= FinanceClock.Start(from));
        if (request.To is DateTime to && to != default)
            query = query.Where(item => item.At < FinanceClock.End(to));

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.At)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<AuditLogDto>
        {
            Items = rows.Select(item => new AuditLogDto(item.Id, item.UserId, item.Action, item.Entity, item.EntityId, item.Data, item.Ip, item.At)).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

public sealed class CreateUploadTokenHandler : IRequestHandler<CreateUploadTokenCommand, UploadTokenDto>
{
    private readonly TimeProvider _time;
    public CreateUploadTokenHandler(TimeProvider time) => _time = time;

    public Task<UploadTokenDto> Handle(CreateUploadTokenCommand request, CancellationToken cancellationToken)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var name = request.FileName.Trim();
        var expireAt = _time.GetUtcNow().UtcDateTime.AddMinutes(15);
        return Task.FromResult(new UploadTokenDto(token, $"stub-upload://{token}", $"stub-file://{token}/{name}", expireAt));
    }
}
