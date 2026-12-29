using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Roles;

public interface IRoleService
{
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<RoleDto> GetRoleByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default);
    Task<RoleDto> UpdateRoleAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken = default);
    Task DeleteRoleAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default);
    Task AssignPermissionsToRoleAsync(Guid roleId, AssignPermissionsToRoleRequest request, CancellationToken cancellationToken = default);
    Task AssignRolesToUserAsync(Guid userId, AssignRolesToUserRequest request, CancellationToken cancellationToken = default);
}

public class RoleService : IRoleService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public RoleService(IApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(
                r.Id,
                r.Name,
                r.Description,
                r.IsSystemRole,
                r.RolePermissions.Select(rp => rp.Permission.Code).ToList()))
            .ToListAsync(cancellationToken);
    }

    public async Task<RoleDto> GetRoleByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await _context.Roles
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RoleDto(
                r.Id,
                r.Name,
                r.Description,
                r.IsSystemRole,
                r.RolePermissions.Select(rp => rp.Permission.Code).ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        return role ?? throw new NotFoundException(nameof(Role), id);
    }

    public async Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var normalized = request.Name.Trim().ToUpperInvariant();
        if (await _context.Roles.AnyAsync(r => r.NormalizedName == normalized, cancellationToken))
        {
            throw new ConflictException($"Role '{request.Name}' already exists.");
        }

        var role = new Role
        {
            Name = request.Name.Trim(),
            NormalizedName = normalized,
            Description = request.Description?.Trim(),
            IsSystemRole = false,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        _context.Roles.Add(role);

        if (request.PermissionIds is { Count: > 0 })
        {
            var validPermissionIds = await _context.Permissions
                .Where(p => request.PermissionIds.Contains(p.Id))
                .Select(p => p.Id)
                .ToListAsync(cancellationToken);

            foreach (var permId in validPermissionIds)
            {
                _context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permId });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Create, nameof(Role), role.Id.ToString(),
            newValues: new { role.Name, role.Description }, cancellationToken: cancellationToken);

        return await GetRoleByIdAsync(role.Id, cancellationToken);
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), id);

        if (role.IsSystemRole && !string.Equals(role.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("System role names cannot be renamed.");
        }

        var oldValues = new { role.Name, role.Description };
        role.Name = request.Name.Trim();
        role.NormalizedName = role.Name.ToUpperInvariant();
        role.Description = request.Description?.Trim();
        role.UpdatedAt = DateTime.UtcNow;
        role.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Update, nameof(Role), role.Id.ToString(),
            oldValues: oldValues, newValues: new { role.Name, role.Description }, cancellationToken: cancellationToken);

        return await GetRoleByIdAsync(role.Id, cancellationToken);
    }

    public async Task DeleteRoleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), id);

        if (role.IsSystemRole)
        {
            throw new BadRequestException("System roles cannot be deleted.");
        }

        _context.Roles.Remove(role);
        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Delete, nameof(Role), role.Id.ToString(),
            oldValues: new { role.Name }, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Module)
            .ThenBy(p => p.Code)
            .Select(p => new PermissionDto(p.Id, p.Code, p.Name, p.Module, p.Description))
            .ToListAsync(cancellationToken);
    }

    public async Task AssignPermissionsToRoleAsync(Guid roleId, AssignPermissionsToRoleRequest request, CancellationToken cancellationToken = default)
    {
        var role = await _context.Roles
            .Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), roleId);

        var validPermissionIds = await _context.Permissions
            .Where(p => request.PermissionIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var oldPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToList();

        _context.RolePermissions.RemoveRange(role.RolePermissions);
        foreach (var permId in validPermissionIds.Distinct())
        {
            _context.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = permId });
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.PermissionChanged, nameof(Role), roleId.ToString(),
            oldValues: new { PermissionIds = oldPermIds },
            newValues: new { PermissionIds = validPermissionIds },
            cancellationToken: cancellationToken);
    }

    public async Task AssignRolesToUserAsync(Guid userId, AssignRolesToUserRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        var validRoleIds = await _context.Roles
            .Where(r => request.RoleIds.Contains(r.Id))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        if (validRoleIds.Count == 0)
        {
            throw new BadRequestException("At least one valid role ID must be provided.");
        }

        var oldRoleIds = user.UserRoles.Select(ur => ur.RoleId).ToList();
        _context.UserRoles.RemoveRange(user.UserRoles);

        foreach (var roleId in validRoleIds.Distinct())
        {
            _context.UserRoles.Add(new UserRole
            {
                UserId = userId,
                RoleId = roleId,
                AssignedBy = _currentUser.Email ?? "System"
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.RoleAssigned, nameof(User), userId.ToString(),
            oldValues: new { RoleIds = oldRoleIds },
            newValues: new { RoleIds = validRoleIds },
            cancellationToken: cancellationToken);
    }
}
