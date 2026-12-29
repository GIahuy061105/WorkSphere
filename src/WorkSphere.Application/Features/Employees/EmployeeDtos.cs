using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Employees;

public class EmployeeQueryParameters : QueryParameters
{
    public Guid? DepartmentId { get; set; }
    public EmploymentStatus? Status { get; set; }
}

public record EmployeeDto(
    Guid Id,
    Guid? UserId,
    Guid DepartmentId,
    string DepartmentName,
    string EmployeeCode,
    string FullName,
    string Email,
    string? PhoneNumber,
    string JobTitle,
    DateTime HireDate,
    EmploymentStatus Status,
    DateTime CreatedAt);

public record CreateEmployeeRequest(
    Guid DepartmentId,
    string EmployeeCode,
    string FullName,
    string Email,
    string? PhoneNumber,
    string JobTitle,
    DateTime HireDate,
    Guid? UserId = null,
    EmploymentStatus Status = EmploymentStatus.Active);

public record UpdateEmployeeRequest(
    Guid DepartmentId,
    string FullName,
    string Email,
    string? PhoneNumber,
    string JobTitle,
    DateTime HireDate,
    EmploymentStatus Status);

public record DepartmentDto(Guid Id, string Name, string Code, string? Description, Guid? ManagerId, int EmployeeCount);
public record CreateDepartmentRequest(string Name, string Code, string? Description, Guid? ManagerId = null);
public record UpdateDepartmentRequest(string Name, string? Description, Guid? ManagerId = null);

public record TeamDto(Guid Id, string Name, Guid DepartmentId, string DepartmentName, Guid? LeaderId, string? Description, int MemberCount);
public record CreateTeamRequest(string Name, Guid DepartmentId, Guid? LeaderId = null, string? Description = null);
public record AddTeamMemberRequest(Guid EmployeeId, string RoleInTeam = "Member");
