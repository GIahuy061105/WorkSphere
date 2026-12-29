using WorkSphere.Domain.Common;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Domain.Entities;

public class Department : SoftDeletableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? ManagerId { get; set; }

    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    public ICollection<Team> Teams { get; set; } = new List<Team>();
}

public class Team : SoftDeletableEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public Guid? LeaderId { get; set; }
    public string? Description { get; set; }

    public Department Department { get; set; } = null!;
    public ICollection<TeamMember> TeamMembers { get; set; } = new List<TeamMember>();
}

public class Employee : SoftDeletableEntity
{
    public Guid? UserId { get; set; }
    public Guid DepartmentId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public DateTime HireDate { get; set; }
    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;

    public User? User { get; set; }
    public Department Department { get; set; } = null!;
    public ICollection<TeamMember> TeamMemberships { get; set; } = new List<TeamMember>();
}

public class TeamMember
{
    public Guid TeamId { get; set; }
    public Guid EmployeeId { get; set; }
    public string RoleInTeam { get; set; } = "Member";
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public Team Team { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}
