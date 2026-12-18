using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class TeamEditViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên đội.")]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }
    public int? ProjectId { get; set; }
    public int? LeaderId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class TeamMemberAddViewModel
{
    [Range(1, int.MaxValue)]
    public int TeamId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn nhân viên.")]
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }
    [StringLength(50)]
    public string? RoleInTeam { get; set; }
}

public sealed class TeamIndexViewModel
{
    public required IReadOnlyList<TeamListItem> Teams { get; init; }
    public string? Keyword { get; init; }
    public int? ProjectId { get; init; }
    public bool? IsActive { get; init; }
    public int Page { get; init; }
    public int Total { get; init; }
    public int PageCount => Math.Max(1, (Total + 19) / 20);
    public bool CanCreate { get; init; }
}

public sealed record TeamListItem(int Id, string Name, string? Description, string? ProjectName,
    string? LeaderName, bool IsActive, bool CanManage, IReadOnlyList<TeamMemberItem> Members,
    IReadOnlyList<HrOption> Candidates);
public sealed record TeamMemberItem(int Id, string EmployeeCode, string? FullName,
    string? RoleInTeam, DateTime JoinedAt, DateTime? LeftAt, bool IsActive, bool EmployeeIsActive);
public sealed record HrOption(int Id, string Name);
public sealed record TeamFormData(TeamEditViewModel Form, IReadOnlyList<HrOption> Projects,
    IReadOnlyList<HrOption> Leaders, bool CanChooseMobile);

public sealed record TeamProjectItem(int? ProjectId, string ProjectCode, string ProjectName,
    ProjectStatus? Status, int ActiveTeams, int ActiveMembers);

public sealed class TeamProjectIndexViewModel
{
    public required IReadOnlyList<TeamProjectItem> Projects { get; init; }
    public required IReadOnlyList<HrOption> ProjectOptions { get; init; }
    public string? Keyword { get; init; }
    public int? ProjectId { get; init; }
    public bool? IsActive { get; init; }
    public int Page { get; init; }
    public int Total { get; init; }
    public bool CanCreate { get; init; }
}

public sealed record TeamProjectDetailViewModel(int? ProjectId, string ProjectCode, string ProjectName,
    bool CanCreate, TeamIndexViewModel TeamPage);
