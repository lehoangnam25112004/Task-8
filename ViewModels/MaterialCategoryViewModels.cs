using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class MaterialCategoryEditViewModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên nhóm."), StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(500)] public string? Description { get; set; }
    public string? ConcurrencyStamp { get; set; }
}

public sealed record MaterialCategoryRow(MaterialCategory Category, int MaterialCount);
