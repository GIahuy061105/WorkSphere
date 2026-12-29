using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.API.Extensions;
using WorkSphere.Application.Common.Models;
using WorkSphere.Application.Features.Projects;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1/projects")]
public class ProjectsController : ControllerBase
{
    private readonly IProjectService _projectService;

    public ProjectsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    [HasPermission(Permissions.ProjectsView)]
    public async Task<ActionResult<PagedResult<ProjectDto>>> GetProjects(
        [FromQuery] ProjectQueryParameters query,
        CancellationToken cancellationToken)
        => Ok(await _projectService.GetProjectsAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.ProjectsView)]
    public async Task<ActionResult<ProjectDto>> GetProject(Guid id, CancellationToken cancellationToken)
        => Ok(await _projectService.GetProjectByIdAsync(id, cancellationToken));

    [HttpGet("{id:guid}/overview")]
    [HasPermission(Permissions.ProjectsView)]
    public async Task<ActionResult<ProjectOverviewDto>> GetOverview(Guid id, CancellationToken cancellationToken)
        => Ok(await _projectService.GetProjectOverviewAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(Permissions.ProjectsCreate)]
    public async Task<ActionResult<ProjectDto>> CreateProject(
        [FromBody] CreateProjectRequest request,
        [FromServices] IValidator<CreateProjectRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _projectService.CreateProjectAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetProject), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.ProjectsUpdate)]
    public async Task<ActionResult<ProjectDto>> UpdateProject(
        Guid id,
        [FromBody] UpdateProjectRequest request,
        [FromServices] IValidator<UpdateProjectRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _projectService.UpdateProjectAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/members")]
    [HasPermission(Permissions.ProjectsManageMembers)]
    public async Task<IActionResult> AddMember(
        Guid id,
        [FromBody] AddProjectMemberRequest request,
        [FromServices] IValidator<AddProjectMemberRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        await _projectService.AddMemberAsync(id, request, cancellationToken);
        return NoContent();
    }
}
