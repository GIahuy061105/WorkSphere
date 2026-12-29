using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.API.Extensions;
using WorkSphere.Application.Common.Models;
using WorkSphere.Application.Features.Employees;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1")]
public class EmployeesController : ControllerBase
{
    private readonly IEmployeeService _employeeService;

    public EmployeesController(IEmployeeService employeeService)
    {
        _employeeService = employeeService;
    }

    [HttpGet("employees")]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<ActionResult<PagedResult<EmployeeDto>>> GetEmployees(
        [FromQuery] EmployeeQueryParameters query,
        CancellationToken cancellationToken)
        => Ok(await _employeeService.GetEmployeesAsync(query, cancellationToken));

    [HttpGet("employees/{id:guid}")]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<ActionResult<EmployeeDto>> GetEmployee(Guid id, CancellationToken cancellationToken)
        => Ok(await _employeeService.GetEmployeeByIdAsync(id, cancellationToken));

    [HttpPost("employees")]
    [HasPermission(Permissions.EmployeesCreate)]
    public async Task<ActionResult<EmployeeDto>> CreateEmployee(
        [FromBody] CreateEmployeeRequest request,
        [FromServices] IValidator<CreateEmployeeRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _employeeService.CreateEmployeeAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetEmployee), new { id = created.Id }, created);
    }

    [HttpPut("employees/{id:guid}")]
    [HasPermission(Permissions.EmployeesUpdate)]
    public async Task<ActionResult<EmployeeDto>> UpdateEmployee(
        Guid id,
        [FromBody] UpdateEmployeeRequest request,
        [FromServices] IValidator<UpdateEmployeeRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _employeeService.UpdateEmployeeAsync(id, request, cancellationToken));
    }

    [HttpDelete("employees/{id:guid}")]
    [HasPermission(Permissions.EmployeesDelete)]
    public async Task<IActionResult> DeleteEmployee(Guid id, CancellationToken cancellationToken)
    {
        await _employeeService.DeleteEmployeeAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("departments")]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetDepartments(CancellationToken cancellationToken)
        => Ok(await _employeeService.GetDepartmentsAsync(cancellationToken));

    [HttpPost("departments")]
    [HasPermission(Permissions.EmployeesCreate)]
    public async Task<ActionResult<DepartmentDto>> CreateDepartment(
        [FromBody] CreateDepartmentRequest request,
        [FromServices] IValidator<CreateDepartmentRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _employeeService.CreateDepartmentAsync(request, cancellationToken));
    }

    [HttpPut("departments/{id:guid}")]
    [HasPermission(Permissions.EmployeesUpdate)]
    public async Task<ActionResult<DepartmentDto>> UpdateDepartment(
        Guid id,
        [FromBody] UpdateDepartmentRequest request,
        CancellationToken cancellationToken)
        => Ok(await _employeeService.UpdateDepartmentAsync(id, request, cancellationToken));

    [HttpDelete("departments/{id:guid}")]
    [HasPermission(Permissions.EmployeesDelete)]
    public async Task<IActionResult> DeleteDepartment(Guid id, CancellationToken cancellationToken)
    {
        await _employeeService.DeleteDepartmentAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("teams")]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<ActionResult<IReadOnlyList<TeamDto>>> GetTeams([FromQuery] Guid? departmentId, CancellationToken cancellationToken)
        => Ok(await _employeeService.GetTeamsAsync(departmentId, cancellationToken));

    [HttpPost("teams")]
    [HasPermission(Permissions.EmployeesCreate)]
    public async Task<ActionResult<TeamDto>> CreateTeam(
        [FromBody] CreateTeamRequest request,
        [FromServices] IValidator<CreateTeamRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _employeeService.CreateTeamAsync(request, cancellationToken));
    }

    [HttpPost("teams/{id:guid}/members")]
    [HasPermission(Permissions.EmployeesUpdate)]
    public async Task<IActionResult> AddTeamMember(Guid id, [FromBody] AddTeamMemberRequest request, CancellationToken cancellationToken)
    {
        await _employeeService.AddTeamMemberAsync(id, request, cancellationToken);
        return NoContent();
    }
}
