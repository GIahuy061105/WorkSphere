using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.API.Extensions;
using WorkSphere.Application.Common.Models;
using WorkSphere.Application.Features.Tasks;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1/tasks")]
public class TasksController : ControllerBase
{
    private readonly ITaskService _taskService;

    public TasksController(ITaskService taskService)
    {
        _taskService = taskService;
    }

    [HttpGet]
    [HasPermission(Permissions.TasksView)]
    public async Task<ActionResult<PagedResult<TaskDto>>> GetTasks(
        [FromQuery] TaskQueryParameters query,
        CancellationToken cancellationToken)
        => Ok(await _taskService.GetTasksAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.TasksView)]
    public async Task<ActionResult<TaskDto>> GetTask(Guid id, CancellationToken cancellationToken)
        => Ok(await _taskService.GetTaskByIdAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(Permissions.TasksCreate)]
    public async Task<ActionResult<TaskDto>> CreateTask(
        [FromBody] CreateTaskRequest request,
        [FromServices] IValidator<CreateTaskRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _taskService.CreateTaskAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetTask), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<ActionResult<TaskDto>> UpdateTask(
        Guid id,
        [FromBody] UpdateTaskRequest request,
        [FromServices] IValidator<UpdateTaskRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _taskService.UpdateTaskAsync(id, request, cancellationToken));
    }

    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<ActionResult<TaskDto>> ChangeStatus(
        Guid id,
        [FromBody] ChangeTaskStatusRequest request,
        CancellationToken cancellationToken)
        => Ok(await _taskService.ChangeStatusAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/assign")]
    [HasPermission(Permissions.TasksAssign)]
    public async Task<IActionResult> AssignTask(
        Guid id,
        [FromBody] AssignTaskRequest request,
        [FromServices] IValidator<AssignTaskRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        await _taskService.AssignTaskAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/comments")]
    [HasPermission(Permissions.TasksView)]
    public async Task<ActionResult<TaskCommentDto>> AddComment(
        Guid id,
        [FromBody] AddTaskCommentRequest request,
        [FromServices] IValidator<AddTaskCommentRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _taskService.AddCommentAsync(id, request, cancellationToken));
    }

    [HttpGet("{id:guid}/history")]
    [HasPermission(Permissions.TasksView)]
    public async Task<ActionResult<IReadOnlyList<TaskHistoryDto>>> GetHistory(Guid id, CancellationToken cancellationToken)
        => Ok(await _taskService.GetHistoryAsync(id, cancellationToken));

    [HttpPost("{id:guid}/subtasks")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<ActionResult<SubtaskDto>> AddSubtask(
        Guid id,
        [FromBody] AddSubtaskRequest request,
        [FromServices] IValidator<AddSubtaskRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _taskService.AddSubtaskAsync(id, request, cancellationToken));
    }

    [HttpPatch("{id:guid}/subtasks/{subtaskId:guid}/toggle")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<ActionResult<SubtaskDto>> ToggleSubtask(Guid id, Guid subtaskId, CancellationToken cancellationToken)
        => Ok(await _taskService.ToggleSubtaskAsync(id, subtaskId, cancellationToken));

    [HttpPost("{id:guid}/dependencies")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<IActionResult> AddDependency(Guid id, [FromBody] AddTaskDependencyRequest request, CancellationToken cancellationToken)
    {
        await _taskService.AddDependencyAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/time-entries")]
    [HasPermission(Permissions.TasksUpdate)]
    public async Task<IActionResult> LogTime(
        Guid id,
        [FromBody] LogTimeEntryRequest request,
        [FromServices] IValidator<LogTimeEntryRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        await _taskService.LogTimeAsync(id, request, cancellationToken);
        return NoContent();
    }
}
