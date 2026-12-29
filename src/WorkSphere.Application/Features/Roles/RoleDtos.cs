namespace WorkSphere.Application.Features.Roles;

public record RoleDto(Guid Id, string Name, string? Description, bool IsSystemRole, IReadOnlyList<string> Permissions);

public record PermissionDto(Guid Id, string Code, string Name, string Module, string? Description);

public record CreateRoleRequest(string Name, string? Description, List<Guid>? PermissionIds = null);

public record UpdateRoleRequest(string Name, string? Description);

public record AssignPermissionsToRoleRequest(List<Guid> PermissionIds);

public record AssignRolesToUserRequest(List<Guid> RoleIds);
