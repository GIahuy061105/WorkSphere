using FluentValidation;

namespace WorkSphere.Application.Features.Roles;

public class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public class AssignPermissionsToRoleRequestValidator : AbstractValidator<AssignPermissionsToRoleRequest>
{
    public AssignPermissionsToRoleRequestValidator()
    {
        RuleFor(x => x.PermissionIds).NotNull();
    }
}

public class AssignRolesToUserRequestValidator : AbstractValidator<AssignRolesToUserRequest>
{
    public AssignRolesToUserRequestValidator()
    {
        RuleFor(x => x.RoleIds).NotNull().NotEmpty();
    }
}
