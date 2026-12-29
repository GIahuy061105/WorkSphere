using Microsoft.AspNetCore.Mvc;
using WorkSphere.Application.Features.Reports;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1/reports")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("dashboard")]
    [HasPermission(Permissions.ReportsView)]
    public async Task<ActionResult<DashboardSummaryDto>> GetDashboard(CancellationToken cancellationToken)
        => Ok(await _reportService.GetDashboardAsync(cancellationToken));

    [HttpGet("projects")]
    [HasPermission(Permissions.ReportsView)]
    public async Task<ActionResult<IReadOnlyList<ProjectReportDto>>> GetProjectReports(CancellationToken cancellationToken)
        => Ok(await _reportService.GetProjectReportsAsync(cancellationToken));

    [HttpGet("employees")]
    [HasPermission(Permissions.ReportsView)]
    public async Task<ActionResult<IReadOnlyList<EmployeeReportDto>>> GetEmployeeReports(
        [FromQuery] Guid? departmentId,
        CancellationToken cancellationToken)
        => Ok(await _reportService.GetEmployeeReportsAsync(departmentId, cancellationToken));

    [HttpGet("overdue-tasks")]
    [HasPermission(Permissions.ReportsView)]
    public async Task<ActionResult<IReadOnlyList<OverdueTaskReportDto>>> GetOverdueTasks(CancellationToken cancellationToken)
        => Ok(await _reportService.GetOverdueTasksAsync(cancellationToken));
}
