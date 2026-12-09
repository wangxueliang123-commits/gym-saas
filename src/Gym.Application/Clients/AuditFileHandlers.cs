using System.Security.Cryptography;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Finance;
using Gym.Domain.Operations;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public record AuditLogDto(long Id, long? UserId, string Action, string Entity, long? EntityId, string? Data, string? Ip, DateTime At);

public record ListAuditLogsQuery(string? Entity, string? Action, DateTime? From, DateTime? To, int Page, int PageSize) : IRequest<PagedResult<AuditLogDto>>;

public record UploadTokenDto(string Token, string UploadUrl, string FileUrl, DateTime ExpireAt);

public record CreateUploadTokenCommand(string FileName, string? ContentType) : IRequest<UploadTokenDto>;

public record StoredFileDto(string Token, string FileName, string? ContentType, long Size, string FileUrl);

public record UploadFileCommand(string Token, string? ContentType, byte[] Content) : IRequest<StoredFileDto>;

public record DownloadFileQuery(string Token) : IRequest<DownloadFileResult>;

public record DownloadFileResult(string FileName, string ContentType, byte[] Content);

public sealed record PendingUpload(long TenantId, long StoreId, long UserId, string FileName, string? ContentType, DateTime ExpireAt);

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
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly TimeProvider _time;

    public CreateUploadTokenHandler(ITenantContext tenant, ICacheService cache, TimeProvider time)
    {
        _tenant = tenant;
        _cache = cache;
        _time = time;
    }

    public async Task<UploadTokenDto> Handle(CreateUploadTokenCommand request, CancellationToken cancellationToken)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var name = Path.GetFileName(request.FileName.Trim());
        var expireAt = _time.GetUtcNow().UtcDateTime.AddMinutes(15);
        await _cache.SetAsync(UploadTokens.Key(token), new PendingUpload(_tenant.TenantId, _tenant.StoreId, _tenant.UserId, name, request.ContentType, expireAt), TimeSpan.FromMinutes(15), cancellationToken);
        var uploadUrl = $"/api/v1/admin/files/{token}/content";
        var fileUrl = $"/api/v1/admin/files/{token}?name={name}";
        return new UploadTokenDto(token, uploadUrl, fileUrl, expireAt);
    }
}

public sealed class UploadFileCommandValidator : AbstractValidator<UploadFileCommand>
{
    public UploadFileCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Content).NotNull().Must(content => content.Length > 0 && content.Length <= UploadTokens.MaxBytes).WithMessage("文件不能为空，且不超过 5MB");
    }
}

public sealed class UploadFileHandler : IRequestHandler<UploadFileCommand, StoredFileDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly IFileStorage _storage;
    private readonly TimeProvider _time;

    public UploadFileHandler(IGymDbContext db, ITenantContext tenant, ICacheService cache, IFileStorage storage, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _storage = storage;
        _time = time;
    }

    public async Task<StoredFileDto> Handle(UploadFileCommand request, CancellationToken cancellationToken)
    {
        var pending = await _cache.GetAsync<PendingUpload>(UploadTokens.Key(request.Token), cancellationToken)
            ?? throw new BusinessException(ErrorCodes.ValidationFailed, "上传凭证无效或已过期");
        if (pending.ExpireAt <= _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.ValidationFailed, "上传凭证无效或已过期");
        if (pending.TenantId != _tenant.TenantId)
            throw new BusinessException(ErrorCodes.PermissionDenied, "无权限");
        var name = Path.GetFileName(pending.FileName);
        if (string.IsNullOrWhiteSpace(name) || name.Contains("..", StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.ValidationFailed, "文件名无效");
        var relative = $"{pending.TenantId}/{request.Token}/{name}";
        await using var stream = new MemoryStream(request.Content, writable: false);
        await _storage.SaveAsync(relative, stream, cancellationToken);
        var entity = new StoredFile
        {
            TenantId = pending.TenantId,
            StoreId = pending.StoreId,
            Token = request.Token,
            FileName = name,
            ContentType = string.IsNullOrWhiteSpace(request.ContentType) ? pending.ContentType : request.ContentType,
            RelativePath = relative,
            Size = request.Content.LongLength,
            CreatedBy = _tenant.UserId
        };
        _db.StoredFiles.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync(UploadTokens.Key(request.Token), cancellationToken);
        return new StoredFileDto(entity.Token, entity.FileName, entity.ContentType, entity.Size, $"/api/v1/admin/files/{entity.Token}?name={entity.FileName}");
    }
}

public sealed class DownloadFileHandler : IRequestHandler<DownloadFileQuery, DownloadFileResult>
{
    private readonly IGymDbContext _db;
    private readonly IFileStorage _storage;

    public DownloadFileHandler(IGymDbContext db, IFileStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    public async Task<DownloadFileResult> Handle(DownloadFileQuery request, CancellationToken cancellationToken)
    {
        var file = await _db.StoredFiles.AsNoTracking().FirstOrDefaultAsync(item => item.Token == request.Token, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "文件不存在");
        var bytes = await _storage.ReadAsync(file.RelativePath, cancellationToken);
        var type = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
        return new DownloadFileResult(file.FileName, type, bytes);
    }
}

internal static class UploadTokens
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public static string Key(string token) => "upload:" + token.Trim();
}
