using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.ViewModels;

public sealed class DepartmentFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên phòng ban."), StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(500)]
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
