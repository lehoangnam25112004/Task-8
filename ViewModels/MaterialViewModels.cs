using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Http;
using System.Diagnostics.CodeAnalysis;
using ConstructionProjectManagement.Services;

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
    [StringLength(100)]
    [Display(Name = "Nhóm vật tư")]
    public string? Category { get; set; }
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

public sealed class MaterialAdjustmentViewModel
{
    public int MaterialId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn dự án.")]
    public int ProjectId { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn loại giao dịch.")]
    public MaterialAdjustmentKind? Kind { get; set; }
    [Range(typeof(decimal), "0.001", "999999999999999.999", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true, ErrorMessage = "Số lượng không hợp lệ.")]
    public decimal Quantity { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập lý do."), StringLength(500)]
    public string Reason { get; set; } = string.Empty;
    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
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
    bool IsActive, decimal? CurrentStock, string? Category = null);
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
    public bool CanAdjustStock { get; init; }
    public IReadOnlyList<MaterialCategoryRow> Categories { get; init; } = [];
}

public sealed record MaterialIndexPageViewModel(
    MaterialIndexViewModel Access,
    PagedTableViewModel<MaterialCatalogRow> Materials,
    PagedTableViewModel<MaterialRequestRow> Requests)
{
    public MaterialHistoryPageViewModel? History { get; set; }
    public PagedTableViewModel<MaterialCategoryRow> Categories { get; set; } = null!;

    public static bool TryCreate(MaterialIndexViewModel index, IQueryCollection query, int catalogPage, int requestPage,
        [NotNullWhen(true)] out MaterialIndexPageViewModel? result)
    {
        var catalogStatus = query["catalogStatus"].ToString();
        var catalogUnit = query["catalogUnit"].ToString();
        var catalogCategory = query["catalogCategory"].ToString();
        var categoryStatus = query["groupStatus"].ToString();
        var requestStatus = query["requestStatus"].ToString();
        var requestProject = query["requestProject"].ToString();
        var projectId = 0;
        var statuses = Enum.GetValues<MaterialRequestStatus>();
        if (catalogStatus is not ("" or "active" or "inactive") || categoryStatus is not ("" or "active" or "inactive") ||
            (requestStatus.Length > 0 && !statuses.Any(status => status.ToString() == requestStatus)) ||
            (requestProject.Length > 0 && (!int.TryParse(requestProject, out projectId) || projectId < 1)))
        {
            result = null;
            return false;
        }

        var units = index.Materials.Select(item => item.Unit).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item).Select(unit => new TableFilterOption(unit, unit)).ToList();
        var categories = index.Categories.Where(item => item.Category.IsActive).Select(item => item.Category.Name)
            .Concat(index.Materials.Select(item => item.Category).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!))
            .DistinctBy(MaterialCategoryService.Normalize).OrderBy(value => value)
            .Select(value => new TableFilterOption(value!, value!)).ToList();
        if (catalogCategory.Length > 0 && !categories.Any(option => option.Value == catalogCategory))
            categories.Add(new(catalogCategory, catalogCategory));
        if (catalogUnit.Length > 0 && !units.Any(option => option.Value == catalogUnit))
            units.Add(new(catalogUnit, catalogUnit));
        var projects = index.Requests.Select(row => row.Request.Project).DistinctBy(project => project.Id)
            .OrderBy(project => project.ProjectCode)
            .Select(project => new TableFilterOption(project.Id.ToString(), $"{project.ProjectCode} - {project.Name}")).ToList();
        if (requestProject.Length > 0 && !projects.Any(option => option.Value == requestProject))
            projects.Add(new(requestProject, "Dự án không có trong danh sách"));
        var catalogFilters = new[] {
            new TableFilter("catalogStatus", "Trạng thái vật tư", catalogStatus,
                [new("", "Tất cả trạng thái"), new("active", "Đang hoạt động"), new("inactive", "Ngừng hoạt động")]),
            new TableFilter("catalogUnit", "Đơn vị tính", catalogUnit, [new("", "Tất cả đơn vị"), .. units]),
            new TableFilter("catalogCategory", "Nhóm vật tư", catalogCategory, [new("", "Tất cả nhóm"), .. categories]) };
        var requestFilters = new[] {
            new TableFilter("requestStatus", "Trạng thái phiếu", requestStatus,
                [new("", "Tất cả trạng thái"), .. statuses.Select(status => new TableFilterOption(status.ToString(), MaterialRequestPresentation.StatusLabel(status)))]),
            new TableFilter("requestProject", "Dự án", requestProject, [new("", "Tất cả dự án"), .. projects]) };

        var catalog = PagedTableViewModel<MaterialCatalogRow>.FromVisible(index.Materials.Where(item =>
                (catalogStatus == "" || item.IsActive == (catalogStatus == "active")) &&
                (catalogUnit == "" || string.Equals(item.Unit, catalogUnit, StringComparison.OrdinalIgnoreCase)) &&
                (catalogCategory == "" || item.Category is not null &&
                    MaterialCategoryService.Normalize(item.Category) == MaterialCategoryService.Normalize(catalogCategory))),
            query["catalogKeyword"].ToString(), catalogPage,
            item => [item.MaterialCode, item.Name, item.Category, item.Unit, item.IsActive ? "Đang hoạt động" : "Ngừng hoạt động",
                item.CurrentStock?.ToString()], "catalogKeyword", "catalogPage", "material-catalog-tab", catalogFilters);
        var requests = PagedTableViewModel<MaterialRequestRow>.FromVisible(index.Requests.Where(row =>
                (requestStatus == "" || row.Request.Status.ToString() == requestStatus) &&
                (requestProject == "" || row.Request.ProjectId == projectId)),
            query["requestKeyword"].ToString(), requestPage,
            row => [row.Request.Id.ToString(), "#" + row.Request.Id, MaterialRequestPresentation.FormatRequestCode(row.Request.Id),
                row.Request.Project.ProjectCode, row.Request.Project.Name,
                MaterialAuditPresentation.ActorName(row.Request.RequestedBy.FullName, row.Request.RequestedBy.UserName,
                    row.Request.RequestedBy.Email, row.Request.RequestedById),
                string.Join(" ", row.Request.Items.Select(item => $"{item.Material.MaterialCode} {item.Material.Name} {item.QuantityRequested}")),
                MaterialRequestPresentation.StatusLabel(row.Request.Status)], "requestKeyword", "requestPage", "material-requests-tab", requestFilters);
        var groupFilters = new[] { new TableFilter("groupStatus", "Trạng thái", categoryStatus,
            [new("", "Tất cả trạng thái"), new("active", "Đang hoạt động"), new("inactive", "Ngừng hoạt động")]) };
        if (!PagedTableViewModel<MaterialCategoryRow>.TryFromQuery(index.Categories.Where(item =>
                categoryStatus == "" || item.Category.IsActive == (categoryStatus == "active")), query,
                "group", "material-groups-tab", item => [item.Category.Name, item.Category.Description],
                out var groups, groupFilters))
        {
            result = null;
            return false;
        }
        result = new(index, catalog, requests) { Categories = groups };
        return true;
    }
}

public static class MaterialRequestPresentation
{
    public static string FormatRequestCode(int id) => $"PYC-{id:D4}";

    public static string StatusLabel(MaterialRequestStatus status) => status switch
    {
        MaterialRequestStatus.Pending => "Chờ duyệt",
        MaterialRequestStatus.Approved => "Đã duyệt",
        MaterialRequestStatus.Rejected => "Bị từ chối",
        _ => "Đã xuất"
    };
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
    public IReadOnlyDictionary<int, string> AuditMaterialNames { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> AuditRequestMaterialNames { get; init; } = new Dictionary<int, string>();
}

public sealed record MaterialHistoryPageViewModel(MaterialHistoryViewModel History,
    PagedTableViewModel<MaterialTransaction> Transactions, PagedTableViewModel<MaterialAuditLog> Audit)
{
    public static bool TryCreate(MaterialHistoryViewModel history, IQueryCollection query,
        [NotNullWhen(true)] out MaterialHistoryPageViewModel? result)
    {
        var type = query["transactionType"].ToString();
        var adjustmentKind = query["transactionAdjustment"].ToString();
        var project = query["transactionProject"].ToString();
        var entity = query["auditEntity"].ToString();
        var action = query["auditAction"].ToString();
        var projectId = 0;
        var types = Enum.GetValues<MaterialTransactionType>();
        if ((type.Length > 0 && !types.Any(value => value.ToString() == type)) ||
            (adjustmentKind.Length > 0 && !Enum.GetValues<MaterialAdjustmentKind>().Any(value => value.ToString() == adjustmentKind)) ||
            (project.Length > 0 && (!int.TryParse(project, out projectId) || projectId < 1)))
        {
            result = null;
            return false;
        }

        var projects = history.Transactions.Select(row => row.Project).DistinctBy(row => row.Id)
            .OrderBy(row => row.ProjectCode)
            .Select(row => new TableFilterOption(row.Id.ToString(), $"{row.ProjectCode} - {row.Name}")).ToList();
        if (project.Length > 0 && !projects.Any(option => option.Value == project))
            projects.Add(new(project, "Dự án không có trong danh sách"));
        var entities = history.AuditLogs.Select(row => row.EntityType).Distinct().OrderBy(value => value)
            .Select(value => new TableFilterOption(value, MaterialAuditPresentation.EntityLabel(value))).ToList();
        var actions = history.AuditLogs.Select(row => row.Action).Distinct().OrderBy(value => value)
            .Select(value => new TableFilterOption(value, MaterialAuditPresentation.ActionLabel(value))).ToList();
        if (entity.Length > 0 && !entities.Any(option => option.Value == entity))
            entities.Add(new(entity, entity));
        if (action.Length > 0 && !actions.Any(option => option.Value == action))
            actions.Add(new(action, action));
        var transactionFilters = new[] {
            new TableFilter("transactionProject", "Dự án", project, [new("", "Tất cả dự án"), .. projects]),
            new TableFilter("transactionType", "Loại giao dịch", type,
                [new("", "Tất cả loại giao dịch"), .. types.Select(value => new TableFilterOption(value.ToString(), TransactionLabel(value)))]),
            new TableFilter("transactionAdjustment", "Loại điều chỉnh", adjustmentKind,
                [new("", "Tất cả điều chỉnh"), .. Enum.GetValues<MaterialAdjustmentKind>().Select(value =>
                    new TableFilterOption(value.ToString(), AdjustmentLabel(value)))]) };
        var auditFilters = new[] {
            new TableFilter("auditEntity", "Đối tượng kiểm toán", entity, [new("", "Tất cả đối tượng"), .. entities]),
            new TableFilter("auditAction", "Thao tác kiểm toán", action, [new("", "Tất cả thao tác"), .. actions]) };
        if (!PagedTableViewModel<MaterialTransaction>.TryFromQuery(history.Transactions.Where(row =>
                    (type == "" || row.Type.ToString() == type) &&
                    (adjustmentKind == "" || row.AdjustmentKind?.ToString() == adjustmentKind) &&
                    (project == "" || row.ProjectId == projectId)), query,
                "transaction", "material-history-transactions", row => [row.Project.ProjectCode, row.Project.Name,
                    row.MaterialRequestId?.ToString(),
                    row.MaterialRequestId is int requestId ? MaterialRequestPresentation.FormatRequestCode(requestId) : null,
                    row.Material.MaterialCode, row.Material.Name,
                    TransactionLabel(row), row.Notes, row.Quantity.ToString(), row.QuantityBefore?.ToString() ?? "Chưa có dữ liệu lịch sử",
                    row.QuantityAfter?.ToString() ?? "Chưa có dữ liệu lịch sử",
                    MaterialAuditPresentation.ActorName(row.PerformedBy.FullName, row.PerformedBy.UserName, row.PerformedBy.Email, row.PerformedById),
                    row.CreatedAt.ToString()], out var transactions, transactionFilters) ||
            !PagedTableViewModel<MaterialAuditLog>.TryFromQuery(history.AuditLogs.Where(row =>
                    (entity == "" || row.EntityType == entity) && (action == "" || row.Action == action)), query,
                "audit", "material-history-audit", row => [MaterialAuditPresentation.EntityLabel(row.EntityType),
                    row.EntityType == "Material" && history.AuditMaterialNames.TryGetValue(row.EntityId, out var materialName) ? materialName : null,
                    history.AuditRequestMaterialNames.TryGetValue(row.Id, out var requestMaterialNames) ? requestMaterialNames : null,
                    row.EntityType == "MaterialRequest" ? MaterialRequestPresentation.FormatRequestCode(row.EntityId) : null,
                    row.EntityType, row.EntityId.ToString(), MaterialAuditPresentation.ActionLabel(row.Action), row.Action,
                    history.AuditActorNames.TryGetValue(row.PerformedByUserId, out var actor) ? actor : row.PerformedByUserId,
                    row.PerformedByUserId, row.PerformedAt.ToString(), MaterialAuditPresentation.FormatDetail(row.Detail, out _),
                    MaterialAuditPresentation.Summarize(row.Action, row.Detail), row.Detail], out var audit, auditFilters))
        {
            result = null;
            return false;
        }
        result = new(history, transactions, audit);
        return true;
    }

    public static string TransactionLabel(MaterialTransactionType type) => type switch
    {
        MaterialTransactionType.Issue => "Xuất kho",
        MaterialTransactionType.Receipt => "Nhập tồn đầu",
        _ => "Điều chỉnh"
    };

    public static string TransactionLabel(MaterialTransaction transaction) =>
        transaction.Type == MaterialTransactionType.Adjustment && transaction.AdjustmentKind.HasValue
            ? AdjustmentLabel(transaction.AdjustmentKind.Value) : TransactionLabel(transaction.Type);

    public static string AdjustmentLabel(MaterialAdjustmentKind kind) => kind switch
    {
        MaterialAdjustmentKind.Restock => "Nhập bổ sung",
        MaterialAdjustmentKind.Increase => "Điều chỉnh tăng",
        MaterialAdjustmentKind.Decrease => "Điều chỉnh giảm",
        _ => "Điều chỉnh"
    };
}

public sealed class MaterialOptionsViewModel
{
    public required IReadOnlyList<Project> Projects { get; init; }
    public required IReadOnlyList<Models.Task> Tasks { get; init; }
    public required IReadOnlyList<Material> Materials { get; init; }
}
