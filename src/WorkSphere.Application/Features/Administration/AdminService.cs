using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Administration;

public class AuditLogQueryParameters : QueryParameters
{
    public AuditAction? Action { get; set; }
    public string? EntityName { get; set; }
    public Guid? UserId { get; set; }
}

public record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserEmail,
    AuditAction Action,
    string EntityName,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    string? CorrelationId,
    DateTime CreatedAt);

public record SystemSettingDto(string Key, string Value, string? Description, DateTime UpdatedAt, string? UpdatedBy);
public record UpdateSystemSettingRequest(string Value, string? Description = null);

public interface IAdminService
{
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryParameters query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SystemSettingDto>> GetSystemSettingsAsync(CancellationToken cancellationToken = default);
    Task<SystemSettingDto> UpdateSystemSettingAsync(string key, UpdateSystemSettingRequest request, CancellationToken cancellationToken = default);
}

public class AdminService : IAdminService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public AdminService(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryParameters query, CancellationToken cancellationToken = default)
    {
        var q = _context.AuditLogs.AsNoTracking().AsQueryable();

        if (query.Action.HasValue)
            q = q.Where(a => a.Action == query.Action.Value);

        if (!string.IsNullOrWhiteSpace(query.EntityName))
            q = q.Where(a => a.EntityName == query.EntityName);

        if (query.UserId.HasValue)
            q = q.Where(a => a.UserId == query.UserId.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(a =>
                (a.UserEmail != null && a.UserEmail.ToLower().Contains(term)) ||
                a.EntityName.ToLower().Contains(term));
        }

        return await q
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AuditLogDto(
                a.Id,
                a.UserId,
                a.UserEmail,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.OldValues,
                a.NewValues,
                a.IpAddress,
                a.CorrelationId,
                a.CreatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<IReadOnlyList<SystemSettingDto>> GetSystemSettingsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SystemSettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .Select(s => new SystemSettingDto(s.Key, s.Value, s.Description, s.UpdatedAt, s.UpdatedBy))
            .ToListAsync(cancellationToken);
    }

    public async Task<SystemSettingDto> UpdateSystemSettingAsync(string key, UpdateSystemSettingRequest request, CancellationToken cancellationToken = default)
    {
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken)
            ?? throw new NotFoundException(nameof(SystemSetting), key);

        setting.Value = request.Value;
        if (request.Description is not null)
            setting.Description = request.Description;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
        return new SystemSettingDto(setting.Key, setting.Value, setting.Description, setting.UpdatedAt, setting.UpdatedBy);
    }
}
