using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Common;
using Gym.Domain.Members;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Members;

public record ListMemberTagsQuery : IRequest<IReadOnlyList<TagDto>>;

public record CreateMemberTagCommand(string Name) : IRequest<TagDto>;

public record SetMemberTagsCommand(long Id, List<long> TagIds) : IRequest<IReadOnlyList<TagDto>>;

public record BodyTestDto(
    long Id,
    long MemberId,
    decimal? Height,
    decimal? Weight,
    decimal? BodyFat,
    decimal? MuscleMass,
    string? Data,
    DateTime TestAt,
    IReadOnlyList<string> Photos);

public record ListBodyTestsQuery(long MemberId) : IRequest<IReadOnlyList<BodyTestDto>>;

public record CreateBodyTestCommand(
    long MemberId,
    decimal? Height,
    decimal? Weight,
    decimal? BodyFat,
    decimal? MuscleMass,
    string? Data,
    DateTime? TestAt,
    List<string>? Photos = null) : IRequest<BodyTestDto>;

public record MergeMembersCommand(long Id, long SourceId) : IRequest<MemberDetailDto>;

public record ImportMemberRow(
    string Name,
    string Phone,
    int Gender,
    DateTime? Birthday,
    string? Source,
    string? EmergencyContact,
    string? Remark);

public record ImportMembersResult(int Created, int Skipped, IReadOnlyList<string> Errors);

public record ImportMembersCommand(IReadOnlyList<ImportMemberRow> Rows) : IRequest<ImportMembersResult>;

public record MemberExportRow(
    string Id,
    string Name,
    string Phone,
    int Gender,
    string Status,
    string? Source,
    string? EmergencyContact,
    string? Remark,
    DateTime CreatedAt);

public record ExportMembersQuery(MemberListRequest Request) : IRequest<IReadOnlyList<MemberExportRow>>;

public sealed class CreateMemberTagCommandValidator : AbstractValidator<CreateMemberTagCommand>
{
    public CreateMemberTagCommandValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(20).WithMessage("标签名称不能为空");
}

public sealed class SetMemberTagsCommandValidator : AbstractValidator<SetMemberTagsCommand>
{
    public SetMemberTagsCommandValidator() => RuleFor(x => x.Id).GreaterThan(0);
}

public sealed class CreateBodyTestCommandValidator : AbstractValidator<CreateBodyTestCommand>
{
    public CreateBodyTestCommandValidator()
    {
        RuleFor(x => x.MemberId).GreaterThan(0);
        RuleFor(x => x.Data).Must((cmd, _) => cmd.Height is not null || cmd.Weight is not null || cmd.BodyFat is not null || cmd.MuscleMass is not null || !string.IsNullOrWhiteSpace(cmd.Data) || cmd.Photos is { Count: > 0 })
            .WithMessage("请至少填写一项体测数据");
        RuleFor(x => x.Photos).Must(photos => photos is null || photos.Count <= 6).WithMessage("体测照片最多 6 张");
        RuleForEach(x => x.Photos).Must(photo => BodyTestPhotos.IsSafe(photo)).WithMessage("体测照片地址无效");
    }
}

public sealed class MergeMembersCommandValidator : AbstractValidator<MergeMembersCommand>
{
    public MergeMembersCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.SourceId).GreaterThan(0).Must((cmd, sourceId) => sourceId != cmd.Id).WithMessage("不能把会员合并到自己");
    }
}

public sealed class ImportMembersCommandValidator : AbstractValidator<ImportMembersCommand>
{
    public ImportMembersCommandValidator() =>
        RuleFor(x => x.Rows).NotEmpty().Must(rows => rows.Count <= 500).WithMessage("一次最多导入 500 行");
}

public sealed class ListMemberTagsHandler : IRequestHandler<ListMemberTagsQuery, IReadOnlyList<TagDto>>
{
    private readonly IGymDbContext _db;
    public ListMemberTagsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<TagDto>> Handle(ListMemberTagsQuery request, CancellationToken cancellationToken) =>
        await _db.MemberTags.AsNoTracking().OrderBy(tag => tag.Name).Select(tag => new TagDto(tag.Id, tag.Name)).ToListAsync(cancellationToken);
}

public sealed class CreateMemberTagHandler : IRequestHandler<CreateMemberTagCommand, TagDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateMemberTagHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<TagDto> Handle(CreateMemberTagCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await _db.MemberTags.AnyAsync(tag => tag.Name == name, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "标签已存在");

        var tag = new MemberTag
        {
            TenantId = _tenant.TenantId,
            StoreId = 0,
            Name = name,
            CreatedBy = _tenant.UserId
        };
        _db.MemberTags.Add(tag);
        await _db.SaveChangesAsync(cancellationToken);
        return new TagDto(tag.Id, tag.Name);
    }
}

public sealed class SetMemberTagsHandler : IRequestHandler<SetMemberTagsCommand, IReadOnlyList<TagDto>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public SetMemberTagsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<TagDto>> Handle(SetMemberTagsCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var ids = request.TagIds.Distinct().ToArray();
        var tags = await _db.MemberTags.Where(tag => ids.Contains(tag.Id)).ToListAsync(cancellationToken);
        if (tags.Count != ids.Length)
            throw new BusinessException(ErrorCodes.ValidationFailed, "标签不存在");

        var links = await _db.MemberTagLinks.Where(link => link.MemberId == member.Id).ToListAsync(cancellationToken);
        _db.MemberTagLinks.RemoveRange(links);
        foreach (var tag in tags)
        {
            _db.MemberTagLinks.Add(new MemberTagLink
            {
                TenantId = member.TenantId,
                StoreId = member.StoreId,
                MemberId = member.Id,
                TagId = tag.Id,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return tags.OrderBy(tag => tag.Name).Select(tag => new TagDto(tag.Id, tag.Name)).ToList();
    }
}

public sealed class ListBodyTestsHandler : IRequestHandler<ListBodyTestsQuery, IReadOnlyList<BodyTestDto>>
{
    private readonly IGymDbContext _db;
    public ListBodyTestsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<BodyTestDto>> Handle(ListBodyTestsQuery request, CancellationToken cancellationToken)
    {
        if (!await _db.Members.AnyAsync(member => member.Id == request.MemberId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var rows = await _db.BodyTests.AsNoTracking()
            .Where(item => item.MemberId == request.MemberId)
            .OrderByDescending(item => item.TestAt)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new BodyTestDto(item.Id, item.MemberId, item.Height, item.Weight, item.BodyFat, item.MuscleMass, item.Data, item.TestAt, BodyTestPhotos.Read(item.Photos))).ToList();
    }
}

public sealed class CreateBodyTestHandler : IRequestHandler<CreateBodyTestCommand, BodyTestDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public CreateBodyTestHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<BodyTestDto> Handle(CreateBodyTestCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.FirstOrDefaultAsync(item => item.Id == request.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var test = new BodyTest
        {
            TenantId = member.TenantId,
            StoreId = member.StoreId,
            MemberId = member.Id,
            Height = request.Height,
            Weight = request.Weight,
            BodyFat = request.BodyFat,
            MuscleMass = request.MuscleMass,
            Data = request.Data,
            Photos = BodyTestPhotos.Write(request.Photos),
            TestAt = request.TestAt ?? _time.GetUtcNow().UtcDateTime,
            CreatedBy = _tenant.UserId
        };
        _db.BodyTests.Add(test);
        await _db.SaveChangesAsync(cancellationToken);
        return new BodyTestDto(test.Id, test.MemberId, test.Height, test.Weight, test.BodyFat, test.MuscleMass, test.Data, test.TestAt, BodyTestPhotos.Read(test.Photos));
    }
}

internal static class BodyTestPhotos
{
    public static bool IsSafe(string? photo)
    {
        if (string.IsNullOrWhiteSpace(photo) || photo.Length > 500)
            return false;
        if (photo.Contains('\\') || photo.Contains("..", StringComparison.Ordinal))
            return false;
        return photo.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || photo.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || photo.StartsWith("/api/", StringComparison.Ordinal);
    }

    public static string? Write(IReadOnlyList<string>? photos) =>
        photos is null || photos.Count == 0 ? null : JsonSerializer.Serialize(photos, JsonDefaults.Options);

    public static IReadOnlyList<string> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<string>();
        return JsonSerializer.Deserialize<List<string>>(json, JsonDefaults.Options) ?? new List<string>();
    }
}

public sealed class MergeMembersHandler : IRequestHandler<MergeMembersCommand, MemberDetailDto>
{
    private readonly IGymDbContext _db;
    private readonly ISender _sender;

    public MergeMembersHandler(IGymDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task<MemberDetailDto> Handle(MergeMembersCommand request, CancellationToken cancellationToken)
    {
        var target = await _db.Members.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var source = await _db.Members.FirstOrDefaultAsync(item => item.Id == request.SourceId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "待合并会员不存在");

        var cards = await _db.MemberCards.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var card in cards)
            card.MemberId = target.Id;

        var checkins = await _db.Checkins.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var checkin in checkins)
            checkin.MemberId = target.Id;

        var tests = await _db.BodyTests.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var test in tests)
            test.MemberId = target.Id;

        var health = await _db.HealthDeclarations.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var item in health)
            item.MemberId = target.Id;

        var orders = await _db.Orders.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var order in orders)
            order.MemberId = target.Id;

        var classBookings = await _db.ClassBookings.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var booking in classBookings)
            booking.MemberId = target.Id;

        var lessons = await _db.PtLessons.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var lesson in lessons)
            lesson.MemberId = target.Id;

        var packages = await _db.PtPackages.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        foreach (var package in packages)
            package.MemberId = target.Id;

        var sourceLinks = await _db.MemberTagLinks.Where(item => item.MemberId == source.Id).ToListAsync(cancellationToken);
        var targetTagIds = await _db.MemberTagLinks.Where(item => item.MemberId == target.Id).Select(item => item.TagId).ToListAsync(cancellationToken);
        foreach (var link in sourceLinks)
        {
            if (!targetTagIds.Contains(link.TagId))
            {
                link.MemberId = target.Id;
                targetTagIds.Add(link.TagId);
            }
            else
            {
                _db.MemberTagLinks.Remove(link);
            }
        }

        if (!string.IsNullOrWhiteSpace(source.Remark))
            target.Remark = string.IsNullOrWhiteSpace(target.Remark) ? source.Remark : target.Remark + "\n" + source.Remark;
        _db.Members.Remove(source);
        await _db.SaveChangesAsync(cancellationToken);
        return await _sender.Send(new GetMemberQuery(target.Id), cancellationToken);
    }
}

public sealed class ImportMembersHandler : IRequestHandler<ImportMembersCommand, ImportMembersResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly IIdGenerator _ids;

    public ImportMembersHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, IIdGenerator ids)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _ids = ids;
    }

    public async Task<ImportMembersResult> Handle(ImportMembersCommand request, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var created = 0;
        var skipped = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var rowNumber = 1;
        foreach (var row in request.Rows)
        {
            rowNumber++;
            var name = row.Name.Trim();
            var phone = row.Phone.Trim();
            if (string.IsNullOrWhiteSpace(name) || !System.Text.RegularExpressions.Regex.IsMatch(phone, @"^1\d{10}$") || row.Gender is < 0 or > 2)
            {
                errors.Add($"第 {rowNumber} 行姓名、手机号或性别无效");
                skipped++;
                continue;
            }

            var hash = _phones.Hash(phone);
            if (!seen.Add(hash) || await _db.Members.AnyAsync(member => member.PhoneHash == hash, cancellationToken))
            {
                errors.Add($"第 {rowNumber} 行手机号已存在");
                skipped++;
                continue;
            }

            var member = new Member
            {
                Id = _ids.Next(),
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                Name = name,
                PhoneEnc = _phones.Encrypt(phone),
                PhoneHash = hash,
                Gender = row.Gender,
                Birthday = row.Birthday,
                Source = string.IsNullOrWhiteSpace(row.Source) ? "import" : row.Source.Trim(),
                EmergencyContact = row.EmergencyContact,
                Remark = row.Remark,
                Status = Statuses.Active,
                CreatedBy = _tenant.UserId
            };
            member.QrCode = $"MQR-{member.Id}";
            _db.Members.Add(member);
            created++;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new ImportMembersResult(created, skipped, errors);
    }
}

public sealed class ExportMembersHandler : IRequestHandler<ExportMembersQuery, IReadOnlyList<MemberExportRow>>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;

    public ExportMembersHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
    }

    public async Task<IReadOnlyList<MemberExportRow>> Handle(ExportMembersQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Request;
        var members = _db.Members.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            var hash = _phones.Hash(keyword);
            members = members.Where(member => member.Name.Contains(keyword) || member.PhoneHash == hash || member.QrCode == keyword);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
            members = members.Where(member => member.Status == filter.Status);
        if (filter.TagId is not null)
            members = members.Where(member => _db.MemberTagLinks.Any(link => link.MemberId == member.Id && link.TagId == filter.TagId));
        var rows = await members.OrderByDescending(member => member.CreatedAt).Take(5000).ToListAsync(cancellationToken);
        return rows.Select(member => new MemberExportRow(
            member.Id.ToString(),
            member.Name,
            MemberMapper.DisplayPhone(member, _tenant, _phones),
            member.Gender,
            member.Status,
            member.Source,
            member.EmergencyContact,
            member.Remark,
            member.CreatedAt)).ToList();
    }
}
