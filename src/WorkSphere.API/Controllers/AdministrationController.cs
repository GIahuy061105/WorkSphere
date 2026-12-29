using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.Application.Common.Models;
using WorkSphere.Application.Features.Administration;
using WorkSphere.Application.Features.Notifications;
using WorkSphere.Domain.Constants;
using WorkSphere.Infrastructure.Identity;

namespace WorkSphere.API.Controllers;

[ApiController]
[Route("api/v1")]
public class AdministrationController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly INotificationService _notificationService;

    public AdministrationController(IAdminService adminService, INotificationService notificationService)
    {
        _adminService = adminService;
        _notificationService = notificationService;
    }

    [HttpGet("audit-logs")]
    [HasPermission(Permissions.AuditLogsView)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs(
        [FromQuery] AuditLogQueryParameters query,
        CancellationToken cancellationToken)
        => Ok(await _adminService.GetAuditLogsAsync(query, cancellationToken));

    [HttpGet("notifications")]
    [Authorize]
    public async Task<ActionResult<PagedResult<NotificationDto>>> GetNotifications(
        [FromQuery] QueryParameters query,
        [FromQuery] bool? unreadOnly,
        CancellationToken cancellationToken)
        => Ok(await _notificationService.GetMyNotificationsAsync(query, unreadOnly, cancellationToken));

    [HttpPatch("notifications/{id:guid}/read")]
    [Authorize]
    public async Task<IActionResult> MarkNotificationRead(Guid id, CancellationToken cancellationToken)
    {
        await _notificationService.MarkAsReadAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("system-settings")]
    [HasPermission(Permissions.SystemSettingsManage)]
    public async Task<ActionResult<IReadOnlyList<SystemSettingDto>>> GetSystemSettings(CancellationToken cancellationToken)
        => Ok(await _adminService.GetSystemSettingsAsync(cancellationToken));

    [HttpPut("system-settings/{key}")]
    [HasPermission(Permissions.SystemSettingsManage)]
    public async Task<ActionResult<SystemSettingDto>> UpdateSystemSetting(
        string key,
        [FromBody] UpdateSystemSettingRequest request,
        CancellationToken cancellationToken)
        => Ok(await _adminService.UpdateSystemSettingAsync(key, request, cancellationToken));
}
