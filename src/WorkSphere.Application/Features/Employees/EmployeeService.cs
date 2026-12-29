using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Employees;

public interface IEmployeeService
{
    Task<PagedResult<EmployeeDto>> GetEmployeesAsync(EmployeeQueryParameters query, CancellationToken cancellationToken = default);
    Task<EmployeeDto> GetEmployeeByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<EmployeeDto> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken = default);
    Task<EmployeeDto> UpdateEmployeeAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken = default);
    Task DeleteEmployeeAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default);
    Task<DepartmentDto> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken cancellationToken = default);
    Task<DepartmentDto> UpdateDepartmentAsync(Guid id, UpdateDepartmentRequest request, CancellationToken cancellationToken = default);
    Task DeleteDepartmentAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TeamDto>> GetTeamsAsync(Guid? departmentId = null, CancellationToken cancellationToken = default);
    Task<TeamDto> CreateTeamAsync(CreateTeamRequest request, CancellationToken cancellationToken = default);
    Task AddTeamMemberAsync(Guid teamId, AddTeamMemberRequest request, CancellationToken cancellationToken = default);
}

public class EmployeeService : IEmployeeService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public EmployeeService(IApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<PagedResult<EmployeeDto>> GetEmployeesAsync(EmployeeQueryParameters query, CancellationToken cancellationToken = default)
    {
        var q = _context.Employees
            .AsNoTracking()
            .AsQueryable();

        if (query.DepartmentId.HasValue)
            q = q.Where(e => e.DepartmentId == query.DepartmentId.Value);

        if (query.Status.HasValue)
            q = q.Where(e => e.Status == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(e =>
                e.FullName.ToLower().Contains(term) ||
                e.Email.ToLower().Contains(term) ||
                e.EmployeeCode.ToLower().Contains(term) ||
                e.JobTitle.ToLower().Contains(term));
        }

        var desc = !string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        q = query.SortBy?.ToLowerInvariant() switch
        {
            "fullname" => desc ? q.OrderByDescending(e => e.FullName) : q.OrderBy(e => e.FullName),
            "hiredate" => desc ? q.OrderByDescending(e => e.HireDate) : q.OrderBy(e => e.HireDate),
            "employeecode" => desc ? q.OrderByDescending(e => e.EmployeeCode) : q.OrderBy(e => e.EmployeeCode),
            _ => desc ? q.OrderByDescending(e => e.CreatedAt) : q.OrderBy(e => e.CreatedAt)
        };

        return await q
            .Select(e => new EmployeeDto(
                e.Id,
                e.UserId,
                e.DepartmentId,
                e.Department.Name,
                e.EmployeeCode,
                e.FullName,
                e.Email,
                e.PhoneNumber,
                e.JobTitle,
                e.HireDate,
                e.Status,
                e.CreatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<EmployeeDto> GetEmployeeByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var employee = await _context.Employees
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EmployeeDto(
                e.Id,
                e.UserId,
                e.DepartmentId,
                e.Department.Name,
                e.EmployeeCode,
                e.FullName,
                e.Email,
                e.PhoneNumber,
                e.JobTitle,
                e.HireDate,
                e.Status,
                e.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return employee ?? throw new NotFoundException(nameof(Employee), id);
    }

    public async Task<EmployeeDto> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        var deptExists = await _context.Departments.AnyAsync(d => d.Id == request.DepartmentId, cancellationToken);
        if (!deptExists)
            throw new NotFoundException(nameof(Department), request.DepartmentId);

        if (await _context.Employees.AnyAsync(e => e.EmployeeCode == request.EmployeeCode.Trim(), cancellationToken))
            throw new ConflictException($"Employee code '{request.EmployeeCode}' already exists.");

        if (request.UserId.HasValue)
        {
            var userExists = await _context.Users.AnyAsync(u => u.Id == request.UserId.Value, cancellationToken);
            if (!userExists)
                throw new NotFoundException(nameof(User), request.UserId.Value);

            var userAlreadyLinked = await _context.Employees.AnyAsync(e => e.UserId == request.UserId.Value, cancellationToken);
            if (userAlreadyLinked)
                throw new ConflictException("This user is already linked to another employee profile.");
        }

        var employee = new Employee
        {
            DepartmentId = request.DepartmentId,
            UserId = request.UserId,
            EmployeeCode = request.EmployeeCode.Trim(),
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            PhoneNumber = request.PhoneNumber?.Trim(),
            JobTitle = request.JobTitle.Trim(),
            HireDate = request.HireDate,
            Status = request.Status,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        _context.Employees.Add(employee);
        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Create, nameof(Employee), employee.Id.ToString(),
            newValues: new { employee.EmployeeCode, employee.FullName, employee.DepartmentId }, cancellationToken: cancellationToken);

        return await GetEmployeeByIdAsync(employee.Id, cancellationToken);
    }

    public async Task<EmployeeDto> UpdateEmployeeAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        var employee = await _context.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Employee), id);

        if (!await _context.Departments.AnyAsync(d => d.Id == request.DepartmentId, cancellationToken))
            throw new NotFoundException(nameof(Department), request.DepartmentId);

        var oldValues = new { employee.FullName, employee.DepartmentId, employee.JobTitle, employee.Status };

        employee.DepartmentId = request.DepartmentId;
        employee.FullName = request.FullName.Trim();
        employee.Email = request.Email.Trim();
        employee.PhoneNumber = request.PhoneNumber?.Trim();
        employee.JobTitle = request.JobTitle.Trim();
        employee.HireDate = request.HireDate;
        employee.Status = request.Status;
        employee.UpdatedAt = DateTime.UtcNow;
        employee.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Update, nameof(Employee), employee.Id.ToString(),
            oldValues: oldValues, newValues: new { employee.FullName, employee.DepartmentId, employee.JobTitle, employee.Status },
            cancellationToken: cancellationToken);

        return await GetEmployeeByIdAsync(employee.Id, cancellationToken);
    }

    public async Task DeleteEmployeeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var employee = await _context.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Employee), id);

        employee.IsDeleted = true;
        employee.DeletedAt = DateTime.UtcNow;
        employee.DeletedBy = _currentUser.Email;
        employee.Status = EmploymentStatus.Terminated;

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Delete, nameof(Employee), employee.Id.ToString(),
            oldValues: new { employee.EmployeeCode, employee.FullName }, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Departments
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Code, d.Description, d.ManagerId, d.Employees.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<DepartmentDto> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken cancellationToken = default)
    {
        if (await _context.Departments.AnyAsync(d => d.Code == request.Code.Trim(), cancellationToken))
            throw new ConflictException($"Department code '{request.Code}' already exists.");

        var dept = new Department
        {
            Name = request.Name.Trim(),
            Code = request.Code.Trim().ToUpperInvariant(),
            Description = request.Description?.Trim(),
            ManagerId = request.ManagerId,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        _context.Departments.Add(dept);
        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Create, nameof(Department), dept.Id.ToString(),
            newValues: new { dept.Name, dept.Code }, cancellationToken: cancellationToken);

        return new DepartmentDto(dept.Id, dept.Name, dept.Code, dept.Description, dept.ManagerId, 0);
    }

    public async Task<DepartmentDto> UpdateDepartmentAsync(Guid id, UpdateDepartmentRequest request, CancellationToken cancellationToken = default)
    {
        var dept = await _context.Departments.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Department), id);

        dept.Name = request.Name.Trim();
        dept.Description = request.Description?.Trim();
        dept.ManagerId = request.ManagerId;
        dept.UpdatedAt = DateTime.UtcNow;
        dept.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
        var count = await _context.Employees.CountAsync(e => e.DepartmentId == id, cancellationToken);
        return new DepartmentDto(dept.Id, dept.Name, dept.Code, dept.Description, dept.ManagerId, count);
    }

    public async Task DeleteDepartmentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var dept = await _context.Departments.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Department), id);

        var hasEmployees = await _context.Employees.AnyAsync(e => e.DepartmentId == id, cancellationToken);
        if (hasEmployees)
            throw new BadRequestException("Cannot delete a department that still has active employees.");

        dept.IsDeleted = true;
        dept.DeletedAt = DateTime.UtcNow;
        dept.DeletedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TeamDto>> GetTeamsAsync(Guid? departmentId = null, CancellationToken cancellationToken = default)
    {
        var q = _context.Teams.AsNoTracking().AsQueryable();
        if (departmentId.HasValue)
            q = q.Where(t => t.DepartmentId == departmentId.Value);

        return await q
            .OrderBy(t => t.Name)
            .Select(t => new TeamDto(t.Id, t.Name, t.DepartmentId, t.Department.Name, t.LeaderId, t.Description, t.TeamMembers.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<TeamDto> CreateTeamAsync(CreateTeamRequest request, CancellationToken cancellationToken = default)
    {
        var dept = await _context.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DepartmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Department), request.DepartmentId);

        var team = new Team
        {
            Name = request.Name.Trim(),
            DepartmentId = request.DepartmentId,
            LeaderId = request.LeaderId,
            Description = request.Description?.Trim(),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        _context.Teams.Add(team);
        await _context.SaveChangesAsync(cancellationToken);
        return new TeamDto(team.Id, team.Name, team.DepartmentId, dept.Name, team.LeaderId, team.Description, 0);
    }

    public async Task AddTeamMemberAsync(Guid teamId, AddTeamMemberRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _context.Teams.AnyAsync(t => t.Id == teamId, cancellationToken))
            throw new NotFoundException(nameof(Team), teamId);

        if (!await _context.Employees.AnyAsync(e => e.Id == request.EmployeeId, cancellationToken))
            throw new NotFoundException(nameof(Employee), request.EmployeeId);

        var exists = await _context.TeamMembers.AnyAsync(tm => tm.TeamId == teamId && tm.EmployeeId == request.EmployeeId, cancellationToken);
        if (exists)
            throw new ConflictException("Employee is already a member of this team.");

        _context.TeamMembers.Add(new TeamMember
        {
            TeamId = teamId,
            EmployeeId = request.EmployeeId,
            RoleInTeam = request.RoleInTeam
        });
        await _context.SaveChangesAsync(cancellationToken);
    }
}
