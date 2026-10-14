using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Organizations;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Staff;

public record EmployeeDto(
    long Id,
    long UserId,
    string UserName,
    string? DisplayName,
    string? Position,
    DateTime? HireDate,
    decimal BaseSalary,
    string Status,
    long? RoleId,
    string? RoleName);

public record CreateEmployeeCommand(
    string UserName,
    string DisplayName,
    string Password,
    string? Position,
    DateTime? HireDate,
    decimal BaseSalary,
    long RoleId) : IRequest<EmployeeDto>;

public record UpdateEmployeeCommand(
    long Id,
    string DisplayName,
    string? Position,
    DateTime? HireDate,
    decimal BaseSalary,
    long RoleId,
    string Status) : IRequest<EmployeeDto>;

public record ListEmployeesQuery : IRequest<IReadOnlyList<EmployeeDto>>;

public record PermissionPointDto(long Id, string Code, string Name);

public record ListPermissionPointsQuery : IRequest<IReadOnlyList<PermissionPointDto>>;

public record RoleDto(long Id, string Code, string Name, IReadOnlyList<string> PermissionCodes);

public record CreateRoleCommand(string Code, string Name) : IRequest<RoleDto>;

public record ListRolesQuery : IRequest<IReadOnlyList<RoleDto>>;

public record ReplaceRolePermissionsCommand(long Id, List<string> PermissionCodes) : IRequest<RoleDto>;

public sealed class CreateEmployeeCommandValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeCommandValidator()
    {
        RuleFor(x => x.UserName).Matches("^[a-zA-Z0-9_]{4,32}$").WithMessage("用户名需为 4 到 32 位字母、数字或下划线");
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(32).WithMessage("姓名不能为空");
        RuleFor(x => x.Password).MinimumLength(8).MaximumLength(64).WithMessage("密码至少 8 位");
        RuleFor(x => x.Position).MaximumLength(20).WithMessage("岗位过长");
        RuleFor(x => x.BaseSalary).GreaterThanOrEqualTo(0).WithMessage("底薪不能为负");
        RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("请选择角色");
    }
}

public sealed class UpdateEmployeeCommandValidator : AbstractValidator<UpdateEmployeeCommand>
{
    public UpdateEmployeeCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(32).WithMessage("姓名不能为空");
        RuleFor(x => x.Position).MaximumLength(20).WithMessage("岗位过长");
        RuleFor(x => x.BaseSalary).GreaterThanOrEqualTo(0).WithMessage("底薪不能为负");
        RuleFor(x => x.RoleId).GreaterThan(0).WithMessage("请选择角色");
        RuleFor(x => x.Status).Must(status => status is Statuses.Active or Statuses.Disabled).WithMessage("员工状态无效");
    }
}

public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Code).Matches("^[a-zA-Z0-9_]{2,32}$").WithMessage("角色编码需为 2 到 32 位字母、数字或下划线");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(20).WithMessage("角色名称不能为空");
    }
}

public sealed class ReplaceRolePermissionsCommandValidator : AbstractValidator<ReplaceRolePermissionsCommand>
{
    public ReplaceRolePermissionsCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.PermissionCodes).NotNull().WithMessage("请提交权限点");
        RuleForEach(x => x.PermissionCodes).NotEmpty().MaximumLength(64).WithMessage("权限点无效");
    }
}

public sealed class ListEmployeesHandler : IRequestHandler<ListEmployeesQuery, IReadOnlyList<EmployeeDto>>
{
    private readonly IGymDbContext _db;
    public ListEmployeesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<EmployeeDto>> Handle(ListEmployeesQuery request, CancellationToken cancellationToken)
    {
        var employees = await _db.Employees.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        var userIds = employees.Select(item => item.UserId).ToList();
        var users = await _db.Users.AsNoTracking().Where(item => userIds.Contains(item.Id)).ToListAsync(cancellationToken);
        var links = await _db.UserRoles.AsNoTracking().Where(item => userIds.Contains(item.UserId)).ToListAsync(cancellationToken);
        var roles = await _db.Roles.AsNoTracking().ToListAsync(cancellationToken);
        return employees.Select(item =>
        {
            var user = users.FirstOrDefault(row => row.Id == item.UserId);
            var roleId = links.FirstOrDefault(row => row.UserId == item.UserId)?.RoleId;
            var role = roles.FirstOrDefault(row => row.Id == roleId);
            return new EmployeeDto(
                item.Id,
                item.UserId,
                user?.UserName ?? "",
                user?.DisplayName,
                item.Position,
                item.HireDate,
                item.BaseSalary,
                user?.Status ?? Statuses.Disabled,
                role?.Id,
                role?.Name);
        }).ToList();
    }
}

public sealed class CreateEmployeeHandler : IRequestHandler<CreateEmployeeCommand, EmployeeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPasswordHasher _passwords;

    public CreateEmployeeHandler(IGymDbContext db, ITenantContext tenant, IPasswordHasher passwords)
    {
        _db = db;
        _tenant = tenant;
        _passwords = passwords;
    }

    public async Task<EmployeeDto> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken)
    {
        var duplicated = await _db.Users.IgnoreQueryFilters().AnyAsync(item =>
            item.TenantId == _tenant.TenantId && !item.IsDeleted && item.UserName == request.UserName, cancellationToken);
        if (duplicated)
            throw new BusinessException(ErrorCodes.Conflict, "用户名已存在");
        var role = await _db.Roles.FirstOrDefaultAsync(item => item.Id == request.RoleId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "角色不存在");

        var user = new User
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            UserName = request.UserName,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = _passwords.Hash(request.Password),
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);
        var employee = new Employee
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            UserId = user.Id,
            Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim(),
            HireDate = request.HireDate,
            BaseSalary = request.BaseSalary,
            CreatedBy = _tenant.UserId
        };
        _db.Employees.Add(employee);
        _db.UserRoles.Add(new UserRole
        {
            TenantId = _tenant.TenantId,
            StoreId = 0,
            UserId = user.Id,
            RoleId = role.Id,
            CreatedBy = _tenant.UserId
        });
        await _db.SaveChangesAsync(cancellationToken);
        return new EmployeeDto(employee.Id, user.Id, user.UserName, user.DisplayName, employee.Position, employee.HireDate, employee.BaseSalary, user.Status, role.Id, role.Name);
    }
}

public sealed class UpdateEmployeeHandler : IRequestHandler<UpdateEmployeeCommand, EmployeeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateEmployeeHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<EmployeeDto> Handle(UpdateEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "员工不存在");
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Id == employee.UserId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "员工不存在");
        var role = await _db.Roles.FirstOrDefaultAsync(item => item.Id == request.RoleId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "角色不存在");

        user.DisplayName = request.DisplayName.Trim();
        user.Status = request.Status;
        employee.Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim();
        employee.HireDate = request.HireDate;
        employee.BaseSalary = request.BaseSalary;

        var links = await _db.UserRoles.Where(item => item.UserId == user.Id).ToListAsync(cancellationToken);
        foreach (var link in links)
            _db.UserRoles.Remove(link);
        _db.UserRoles.Add(new UserRole
        {
            TenantId = _tenant.TenantId,
            StoreId = 0,
            UserId = user.Id,
            RoleId = role.Id,
            CreatedBy = _tenant.UserId
        });
        await _db.SaveChangesAsync(cancellationToken);
        return new EmployeeDto(employee.Id, user.Id, user.UserName, user.DisplayName, employee.Position, employee.HireDate, employee.BaseSalary, user.Status, role.Id, role.Name);
    }
}

public sealed class ListPermissionPointsHandler : IRequestHandler<ListPermissionPointsQuery, IReadOnlyList<PermissionPointDto>>
{
    private readonly IGymDbContext _db;
    public ListPermissionPointsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PermissionPointDto>> Handle(ListPermissionPointsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Permissions.AsNoTracking().OrderBy(item => item.Code).ToListAsync(cancellationToken);
        return rows.Select(item => new PermissionPointDto(item.Id, item.Code, item.Name)).ToList();
    }
}

public sealed class ListRolesHandler : IRequestHandler<ListRolesQuery, IReadOnlyList<RoleDto>>
{
    private readonly IGymDbContext _db;
    public ListRolesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<RoleDto>> Handle(ListRolesQuery request, CancellationToken cancellationToken) =>
        await StaffMaps.Roles(_db, cancellationToken);
}

public sealed class CreateRoleHandler : IRequestHandler<CreateRoleCommand, RoleDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateRoleHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<RoleDto> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        var duplicated = await _db.Roles.IgnoreQueryFilters().AnyAsync(item =>
            item.TenantId == _tenant.TenantId && !item.IsDeleted && item.Code == request.Code, cancellationToken);
        if (duplicated)
            throw new BusinessException(ErrorCodes.Conflict, "角色编码已存在");
        var role = new Role
        {
            TenantId = _tenant.TenantId,
            StoreId = 0,
            Code = request.Code,
            Name = request.Name.Trim(),
            CreatedBy = _tenant.UserId
        };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync(cancellationToken);
        return new RoleDto(role.Id, role.Code, role.Name, []);
    }
}

public sealed class ReplaceRolePermissionsHandler : IRequestHandler<ReplaceRolePermissionsCommand, RoleDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public ReplaceRolePermissionsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<RoleDto> Handle(ReplaceRolePermissionsCommand request, CancellationToken cancellationToken)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "角色不存在");
        var codes = request.PermissionCodes.Distinct(StringComparer.Ordinal).ToList();
        var permissions = await _db.Permissions.Where(item => codes.Contains(item.Code)).ToListAsync(cancellationToken);
        if (permissions.Count != codes.Count)
            throw new BusinessException(ErrorCodes.ValidationFailed, "权限点不存在");

        var current = await _db.RolePermissions.Where(item => item.RoleId == role.Id).ToListAsync(cancellationToken);
        foreach (var row in current)
            _db.RolePermissions.Remove(row);
        foreach (var permission in permissions)
        {
            _db.RolePermissions.Add(new RolePermission
            {
                TenantId = _tenant.TenantId,
                StoreId = 0,
                RoleId = role.Id,
                PermissionId = permission.Id,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        var roles = await StaffMaps.Roles(_db, cancellationToken);
        return roles.Single(item => item.Id == role.Id);
    }
}

internal static class StaffMaps
{
    public static async Task<IReadOnlyList<RoleDto>> Roles(IGymDbContext db, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(item => item.Code).ToListAsync(cancellationToken);
        var links = await db.RolePermissions.AsNoTracking().ToListAsync(cancellationToken);
        var permissions = await db.Permissions.AsNoTracking().ToListAsync(cancellationToken);
        return roles.Select(role =>
        {
            var codes = links.Where(link => link.RoleId == role.Id)
                .Select(link => permissions.FirstOrDefault(item => item.Id == link.PermissionId)?.Code)
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code!)
                .OrderBy(code => code, StringComparer.Ordinal)
                .ToList();
            return new RoleDto(role.Id, role.Code, role.Name, codes);
        }).ToList();
    }
}
