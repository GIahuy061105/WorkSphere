using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.API.Extensions;
using WorkSphere.Application.Features.Roles;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1")]
public class RolesController : ControllerBase
{
    private readonly IRoleService _roleService;

    public RolesController(IRoleService roleService)
    {
        _roleService = roleService;
    }

    [HttpGet("roles")]
    [HasPermission(Permissions.RolesView)]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> GetRoles(CancellationToken cancellationToken)
        => Ok(await _roleService.GetRolesAsync(cancellationToken));

    [HttpGet("roles/{id:guid}")]
    [HasPermission(Permissions.RolesView)]
    public async Task<ActionResult<RoleDto>> GetRole(Guid id, CancellationToken cancellationToken)
        => Ok(await _roleService.GetRoleByIdAsync(id, cancellationToken));

    [HttpPost("roles")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<ActionResult<RoleDto>> CreateRole(
        [FromBody] CreateRoleRequest request,
        [FromServices] IValidator<CreateRoleRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _roleService.CreateRoleAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetRole), new { id = created.Id }, created);
    }

    [HttpPut("roles/{id:guid}")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<ActionResult<RoleDto>> UpdateRole(
        Guid id,
        [FromBody] UpdateRoleRequest request,
        [FromServices] IValidator<UpdateRoleRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _roleService.UpdateRoleAsync(id, request, cancellationToken));
    }

    [HttpDelete("roles/{id:guid}")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> DeleteRole(Guid id, CancellationToken cancellationToken)
    {
        await _roleService.DeleteRoleAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("permissions")]
    [HasPermission(Permissions.RolesView)]
    public async Task<ActionResult<IReadOnlyList<PermissionDto>>> GetPermissions(CancellationToken cancellationToken)
        => Ok(await _roleService.GetPermissionsAsync(cancellationToken));

    [HttpPost("roles/{id:guid}/permissions")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> AssignPermissions(
        Guid id,
        [FromBody] AssignPermissionsToRoleRequest request,
        [FromServices] IValidator<AssignPermissionsToRoleRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        await _roleService.AssignPermissionsToRoleAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("users/{userId:guid}/roles")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> AssignUserRoles(
        Guid userId,
        [FromBody] AssignRolesToUserRequest request,
        [FromServices] IValidator<AssignRolesToUserRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        await _roleService.AssignRolesToUserAsync(userId, request, cancellationToken);
        return NoContent();
    }
}
