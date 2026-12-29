using FluentValidation;

namespace WorkSphere.Application.Features.Tasks;

public class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator()
    {
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.EstimatedHours).GreaterThanOrEqualTo(0);
    }
}

public class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.EstimatedHours).GreaterThanOrEqualTo(0);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public class AssignTaskRequestValidator : AbstractValidator<AssignTaskRequest>
{
    public AssignTaskRequestValidator()
    {
        RuleFor(x => x.UserIds).NotNull().NotEmpty();
    }
}

public class AddTaskCommentRequestValidator : AbstractValidator<AddTaskCommentRequest>
{
    public AddTaskCommentRequestValidator()
    {
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

public class AddSubtaskRequestValidator : AbstractValidator<AddSubtaskRequest>
{
    public AddSubtaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
    }
}

public class LogTimeEntryRequestValidator : AbstractValidator<LogTimeEntryRequest>
{
    public LogTimeEntryRequestValidator()
    {
        RuleFor(x => x.Hours).GreaterThan(0).LessThanOrEqualTo(24);
    }
}
