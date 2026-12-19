using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.ViewModels;

public sealed class EquipmentEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã thiết bị."), StringLength(50)]
    public string EquipmentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên thiết bị."), StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)] public string? Category { get; set; }

    [StringLength(150)] public string? BrandModel { get; set; }

    [StringLength(100)] public string? SerialNumber { get; set; }

    [DataType(DataType.Date)] public DateTime? PurchaseDate { get; set; }

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Available;

    [StringLength(1000)] public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid ConcurrencyStamp { get; set; }

    public bool NotesOnly { get; set; }
}

public sealed class EquipmentAssignmentViewModel
{
    [Required]
    public int EquipmentId { get; set; }

    [Required]
    public int ProjectId { get; set; }

    public int? TaskId { get; set; }

    [Required]
    public string AssignedToId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn tình trạng khi bàn giao.")]
    public EquipmentCondition? HandoverCondition { get; set; }

    [StringLength(1000)] public string? Notes { get; set; }
}

public sealed class EquipmentIndexViewModel
{
    public required IReadOnlyCollection<Equipment> Equipment { get; init; }
    public required IReadOnlyCollection<EquipmentAssignment> Assignments { get; init; }
    public bool CanCreate { get; init; }
    public bool CanAssign { get; init; }
    public bool CanManageCatalog { get; init; }
    public IReadOnlyCollection<string> CategoryOptions { get; set; } = [];
    public IReadOnlySet<int> EditableEquipmentIds { get; init; } = new HashSet<int>();
    public IReadOnlySet<int> MaintenanceEquipmentIds { get; init; } = new HashSet<int>();
    public IReadOnlySet<int> ReturnAssignmentIds { get; init; } = new HashSet<int>();
    public string? CategoryFilter { get; set; }
    public bool ShowUngrouped { get; set; }
    public IEnumerable<Equipment> FilteredEquipment => Equipment.Where(item =>
        EquipmentCategoryCatalog.Matches(item.Category, CategoryFilter, ShowUngrouped));
    public IEnumerable<EquipmentAssignment> FilteredAssignments => Assignments.Where(item =>
        EquipmentCategoryCatalog.Matches(item.Equipment.Category, CategoryFilter, ShowUngrouped));
}

public sealed record EquipmentIndexPageViewModel(
    EquipmentIndexViewModel Access,
    PagedTableViewModel<Equipment> Equipment,
    PagedTableViewModel<EquipmentAssignment> Assignments)
{
    public static bool TryCreate(EquipmentIndexViewModel index, IQueryCollection query, int equipmentPage, int assignmentPage,
        [NotNullWhen(true)] out EquipmentIndexPageViewModel? result)
    {
        var status = query["equipmentStatus"].ToString();
        var project = query["assignmentProject"].ToString();
        var recipient = query["assignmentRecipient"].ToString();
        var selectedGroup = index.ShowUngrouped ? "u:" : index.CategoryFilter is null ? "" : "n:" + index.CategoryFilter;
        var groupNames = index.Equipment.Select(item => item.Category)
            .Concat(index.CategoryOptions)
            .Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)
            .Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.CurrentCulture).ToList();
        if (index.CategoryFilter is not null && !groupNames.Contains(index.CategoryFilter, StringComparer.Ordinal))
            groupNames.Add(index.CategoryFilter);
        var projectId = 0;
        var statuses = Enum.GetValues<EquipmentStatus>();
        if ((status.Length > 0 && !statuses.Any(item => item.ToString() == status)) ||
            (project.Length > 0 && (!int.TryParse(project, out projectId) || projectId < 1)))
        {
            result = null;
            return false;
        }
        var visibleAssignments = index.FilteredAssignments.ToArray();
        var projects = visibleAssignments.Select(item => item.Project).DistinctBy(item => item.Id)
            .OrderBy(item => item.ProjectCode)
            .Select(item => new TableFilterOption(item.Id.ToString(), $"{item.ProjectCode} - {item.Name}")).ToList();
        var recipients = visibleAssignments.Select(item => item.AssignedTo).DistinctBy(item => item.Id)
            .OrderBy(item => item.FullName)
            .Select(item => new TableFilterOption(item.Id, item.FullName ?? item.UserName ?? item.Id)).ToList();
        if (project.Length > 0 && !projects.Any(item => item.Value == project))
            projects.Add(new(project, "Dự án không có trong danh sách"));
        if (recipient.Length > 0 && !recipients.Any(item => item.Value == recipient))
            recipients.Add(new(recipient, "Người nhận không có trong danh sách"));
        var equipmentFilters = new[] {
            new TableFilter("equipmentGroup", "Nhóm thiết bị", selectedGroup,
                [new("", "Tất cả nhóm"), new("u:", "Chưa phân nhóm"),
                    .. groupNames.Select(name => new TableFilterOption("n:" + name,
                        name == "Chưa phân nhóm" ? "Chưa phân nhóm (giá trị dữ liệu)" : name))]),
            new TableFilter("equipmentStatus", "Tình trạng thiết bị", status,
                [new("", "Tất cả tình trạng"), .. statuses.Select(item => new TableFilterOption(item.ToString(), EquipmentPresentation.StatusLabel(item)))]) };
        var assignmentFilters = new[] {
            new TableFilter("assignmentProject", "Dự án", project, [new("", "Tất cả dự án"), .. projects]),
            new TableFilter("assignmentRecipient", "Người nhận", recipient, [new("", "Tất cả người nhận"), .. recipients]) };
        var equipment = PagedTableViewModel<Equipment>.FromVisible(index.FilteredEquipment.Where(item =>
                status == "" || item.Status.ToString() == status), query["equipmentKeyword"].ToString(), equipmentPage,
            item => [item.EquipmentCode, item.Name, item.Category, EquipmentPresentation.StatusLabel(item.Status)],
            "equipmentKeyword", "equipmentPage", "equipment-list", equipmentFilters,
            ["group", "category", "ungrouped"]);
        var assignments = PagedTableViewModel<EquipmentAssignment>.FromVisible(visibleAssignments.Where(item =>
                (project == "" || item.ProjectId == projectId) && (recipient == "" || item.AssignedToId == recipient)),
            query["assignmentKeyword"].ToString(), assignmentPage,
            item => [item.Equipment.EquipmentCode, item.Equipment.Name, item.Project.ProjectCode,
                item.Project.Name, item.AssignedTo.FullName, item.HandedOverAt.ToLocalTime().ToString()],
            "assignmentKeyword", "assignmentPage", "equipment-assignments", assignmentFilters);
        result = new(index, equipment, assignments);
        return true;
    }
}

public static class EquipmentPresentation
{
    public static string StatusLabel(EquipmentStatus status) => status switch
    {
        EquipmentStatus.Available => "Sẵn sàng",
        EquipmentStatus.InUse => "Đang sử dụng",
        EquipmentStatus.Maintenance => "Bảo trì",
        EquipmentStatus.Damaged => "Hỏng",
        EquipmentStatus.Lost => "Mất",
        EquipmentStatus.Decommissioned => "Ngừng sử dụng",
        _ => "Không xác định"
    };
}

public sealed record EquipmentCategoryGroup(string? Name, int Count);

public sealed class EquipmentCategoryEditViewModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên nhóm."), StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ConcurrencyStamp { get; set; }
}

public sealed class EquipmentGroupsViewModel
{
    public required IReadOnlyList<EquipmentCategoryGroup> Groups { get; init; }
}

public sealed class EquipmentReturnViewModel
{
    public int AssignmentId { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn tình trạng khi thu hồi.")]
    public EquipmentCondition? ReturnCondition { get; set; }
    public bool SendToMaintenance { get; set; }
    [StringLength(1000)] public string? ReturnNotes { get; set; }
}

public sealed class EquipmentMaintenanceViewModel
{
    public int EquipmentId { get; set; }
    public int? ProjectId { get; set; }
    [Required, StringLength(50)] public string MaintenanceType { get; set; } = string.Empty;
    [DataType(DataType.Date)] public DateTime PerformedAt { get; set; } = DateTime.Today;
    [DataType(DataType.Date)] public DateTime? CompletedAt { get; set; }
    public decimal? Cost { get; set; }
    [StringLength(200)] public string? VendorOrAssignee { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public EquipmentStatus StatusAfter { get; set; } = EquipmentStatus.Maintenance;
}

public sealed class EquipmentHistoryViewModel
{
    public required Equipment Equipment { get; init; }
    public required IReadOnlyCollection<EquipmentAssignment> Assignments { get; init; }
    public required IReadOnlyCollection<EquipmentMaintenanceLog> MaintenanceLogs { get; init; }
    public required IReadOnlyCollection<EquipmentAuditLog> AuditLogs { get; init; }
}

public sealed record EquipmentHistoryPageViewModel(EquipmentHistoryViewModel History,
    PagedTableViewModel<EquipmentAssignment> Assignments,
    PagedTableViewModel<EquipmentMaintenanceLog> Maintenance,
    PagedTableViewModel<EquipmentAuditLog> Audit)
{
    public static bool TryCreate(EquipmentHistoryViewModel history, IQueryCollection query,
        [NotNullWhen(true)] out EquipmentHistoryPageViewModel? result)
    {
        var returnState = query["assignmentReturnState"].ToString();
        var project = query["assignmentProject"].ToString();
        var maintenanceType = query["maintenanceType"].ToString();
        var completion = query["maintenanceCompletion"].ToString();
        var action = query["auditAction"].ToString();
        var projectId = 0;
        if (returnState is not ("" or "returned" or "outstanding") ||
            completion is not ("" or "completed" or "pending") ||
            (project.Length > 0 && (!int.TryParse(project, out projectId) || projectId < 1)))
        {
            result = null;
            return false;
        }
        var projects = history.Assignments.Select(item => item.Project).DistinctBy(item => item.Id)
            .OrderBy(item => item.ProjectCode)
            .Select(item => new TableFilterOption(item.Id.ToString(), $"{item.ProjectCode} - {item.Name}")).ToList();
        var types = history.MaintenanceLogs.Select(item => item.MaintenanceType).Distinct().OrderBy(item => item)
            .Select(item => new TableFilterOption(item, Helpers.UiDisplay.Category(item))).ToList();
        var actions = history.AuditLogs.Select(item => item.Action).Distinct().OrderBy(item => item)
            .Select(item => new TableFilterOption(item, Helpers.UiDisplay.Action(item))).ToList();
        if (project.Length > 0 && !projects.Any(item => item.Value == project))
            projects.Add(new(project, "Dự án không có trong danh sách"));
        if (maintenanceType.Length > 0 && !types.Any(item => item.Value == maintenanceType))
            types.Add(new(maintenanceType, Helpers.UiDisplay.Category(maintenanceType)));
        if (action.Length > 0 && !actions.Any(item => item.Value == action))
            actions.Add(new(action, Helpers.UiDisplay.Action(action)));
        var assignmentFilters = new[] {
            new TableFilter("assignmentReturnState", "Trạng thái thu hồi", returnState,
                [new("", "Tất cả trạng thái"), new("returned", "Đã thu hồi"), new("outstanding", "Chưa thu hồi")]),
            new TableFilter("assignmentProject", "Dự án", project, [new("", "Tất cả dự án"), .. projects]) };
        var maintenanceFilters = new[] {
            new TableFilter("maintenanceType", "Loại bảo trì", maintenanceType, [new("", "Tất cả loại bảo trì"), .. types]),
            new TableFilter("maintenanceCompletion", "Trạng thái hoàn tất", completion,
                [new("", "Tất cả trạng thái"), new("completed", "Đã hoàn tất"), new("pending", "Chưa hoàn tất")]) };
        var auditFilters = new[] {
            new TableFilter("auditAction", "Thao tác", action, [new("", "Tất cả thao tác"), .. actions]) };
        if (!PagedTableViewModel<EquipmentAssignment>.TryFromQuery(history.Assignments.Where(item =>
                (returnState == "" || (item.ReturnedAt.HasValue == (returnState == "returned"))) &&
                (project == "" || item.ProjectId == projectId)), query,
                "assignment", "equipment-history-assignments", row => [row.Project.ProjectCode, row.AssignedTo.FullName,
                    row.HandedOverAt.ToLocalTime().ToString(), row.HandoverCondition?.ToString() ?? "Chưa xác minh",
                    row.ReturnedAt?.ToLocalTime().ToString() ?? "Chưa thu hồi", row.ReturnCondition?.ToString()], out var assignments, assignmentFilters) ||
            !PagedTableViewModel<EquipmentMaintenanceLog>.TryFromQuery(history.MaintenanceLogs.Where(item =>
                (maintenanceType == "" || item.MaintenanceType == maintenanceType) &&
                (completion == "" || item.CompletedAt.HasValue == (completion == "completed"))), query,
                "maintenance", "equipment-history-maintenance", row => [row.MaintenanceType, Helpers.UiDisplay.Category(row.MaintenanceType),
                    row.PerformedAt.ToString("dd/MM/yyyy"), row.CompletedAt?.ToString("dd/MM/yyyy"),
                    row.Cost?.ToString(), row.Notes], out var maintenance, maintenanceFilters) ||
            !PagedTableViewModel<EquipmentAuditLog>.TryFromQuery(history.AuditLogs.Where(item =>
                action == "" || item.Action == action), query,
                "audit", "equipment-history-audit", row => [row.OccurredAt.ToLocalTime().ToString(), row.Action,
                    row.OldValue, row.NewValue, row.ReasonOrNotes, Helpers.UiDisplay.Action(row.Action),
                    row.Action == "CategoryChanged" ? null : Helpers.UiDisplay.Status(row.OldValue),
                    row.Action == "CategoryChanged" ? null : Helpers.UiDisplay.Status(row.NewValue)], out var audit, auditFilters))
        {
            result = null;
            return false;
        }
        result = new(history, assignments, maintenance, audit);
        return true;
    }
}
