using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class MaterialEditViewModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập mã vật tư."), StringLength(50)]
    [Display(Name = "Mã vật tư")]
    public string MaterialCode { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập tên vật tư."), StringLength(200)]
    [Display(Name = "Tên vật tư")]
    public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập đơn vị tính."), StringLength(30)]
    [Display(Name = "Đơn vị tính")]
    public string Unit { get; set; } = string.Empty;
    [Range(typeof(decimal), "0", "999999999999999.999", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true, ErrorMessage = "Tồn kho không hợp lệ.")]
    public decimal CurrentStock { get; set; }
    public int? OpeningProjectId { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ConcurrencyStamp { get; set; }
}

public sealed class MaterialRequestCreateViewModel
{
    public int Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn dự án.")]
    public int ProjectId { get; set; }
    public int? TaskId { get; set; }
    [StringLength(500)]
    public string? Notes { get; set; }
    public string? ConcurrencyStamp { get; set; }
    [MinLength(1, ErrorMessage = "Phiếu phải có ít nhất một vật tư.")]
    public List<MaterialRequestLineViewModel> Items { get; set; } = [];
}

public sealed class MaterialRequestLineViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vật tư.")]
    public int MaterialId { get; set; }
    [Range(typeof(decimal), "0.001", "999999999999999.999", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true, ErrorMessage = "Số lượng phải lớn hơn 0 và tối đa 3 chữ số thập phân.")]
    public decimal QuantityRequested { get; set; }
}

public sealed class MaterialIssueViewModel
{
    [Required(ErrorMessage = "Vui lòng tải lại phiếu trước khi xuất.")]
    public string ConcurrencyStamp { get; set; } = string.Empty;
    [StringLength(200)]
    public string? ReceiverName { get; set; }
    [StringLength(500)]
    public string? HandoverNote { get; set; }
    [StringLength(500)]
    public string? DocumentReference { get; set; }
}

public sealed record MaterialCatalogRow(int Id, string MaterialCode, string Name, string Unit,
    bool IsActive, decimal? CurrentStock);
public sealed record MaterialRequestRow(MaterialRequest Request, bool CanEdit, bool CanReview, bool CanIssue);

public sealed class MaterialIndexViewModel
{
    public required IReadOnlyList<MaterialCatalogRow> Materials { get; init; }
    public required IReadOnlyList<MaterialRequestRow> Requests { get; init; }
    public bool CanManageCatalog { get; init; }
    public bool CanCreateRequests { get; init; }
    public bool CanReadRequests { get; init; }
    public bool CanReadHistory { get; init; }
    public bool CanSeeStock { get; init; }
}

public sealed class MaterialRequestDetailsViewModel
{
    public required MaterialRequestRow Row { get; init; }
}

public sealed class MaterialHistoryViewModel
{
    public required IReadOnlyList<MaterialTransaction> Transactions { get; init; }
    public required IReadOnlyList<MaterialAuditLog> AuditLogs { get; init; }
    public IReadOnlyDictionary<string, string> AuditActorNames { get; init; } = new Dictionary<string, string>();
}

public sealed class MaterialOptionsViewModel
{
    public required IReadOnlyList<Project> Projects { get; init; }
    public required IReadOnlyList<Models.Task> Tasks { get; init; }
    public required IReadOnlyList<Material> Materials { get; init; }
}
