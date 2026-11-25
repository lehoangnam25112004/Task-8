using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class EmployeeEditViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã nhân viên.")]
    [StringLength(50)]
    [Display(Name = "Mã nhân viên")]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn tài khoản.")]
    [Display(Name = "Tài khoản")]
    public string UserId { get; set; } = string.Empty;

    [Display(Name = "Bộ phận")]
    public int? DepartmentId { get; set; }

    [Display(Name = "Chức vụ")]
    [StringLength(100)]
    public string? Position { get; set; }

    [Display(Name = "Số điện thoại")]
    [StringLength(20)]
    public string? Phone { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Ngày vào làm")]
    public DateTime? HireDate { get; set; }

    [Display(Name = "Đang hoạt động")]
    public bool IsActive { get; set; } = true;
}

public sealed class EmployeeListViewModel
{
    public required IReadOnlyList<EmployeeListItem> Employees { get; init; }
    public string? Keyword { get; init; }
    public int? DepartmentId { get; init; }
    public bool? IsActive { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; } = 20;
    public int Total { get; init; }
    public int PageCount => Math.Max(1, (Total + PageSize - 1) / PageSize);
    public bool CanManage { get; init; }
}

public sealed record EmployeeListItem(int Id, string EmployeeCode, string? FullName,
    string? DepartmentName, string? Position, bool IsActive, string? Phone, string? UserName,
    IReadOnlyList<string> Projects);
public sealed record EmployeeUserOption(string Id, string Label);
public sealed record EmployeeFormOptions(IReadOnlyList<EmployeeUserOption> Users, IReadOnlyList<HrOption> Departments);

public sealed record EmployeeSaveWarning(int EmployeeId, int OpenTasks, int Equipment, int Incidents, int VacantTeams)
{
    public bool HasWarnings => OpenTasks + Equipment + Incidents + VacantTeams > 0;
    public override string ToString() =>
        $"Cần bàn giao: {OpenTasks} công việc mở, {Equipment} thiết bị chưa trả, {Incidents} sự cố chưa đóng; {VacantTeams} đội cần chỉ định đội trưởng mới.";
}

