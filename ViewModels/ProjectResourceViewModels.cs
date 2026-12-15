using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Http;
using System.Diagnostics.CodeAnalysis;

namespace ConstructionProjectManagement.ViewModels;

public sealed record ProjectMaterialRow(string? Code, string Name, string Unit, string? Category,
    decimal? Issued, decimal? Used, decimal? Remaining, bool UnitMismatch, bool Unlinked);

public sealed record ProjectEquipmentRow(EquipmentAssignment Assignment, decimal OperatingHours,
    decimal DowntimeHours, bool CanReturn);

public sealed record ProjectResourceViewModel(
    PagedTableViewModel<ProjectMaterialRow>? Materials,
    PagedTableViewModel<ProjectEquipmentRow> Equipment,
    bool CanSeeMaterialQuantities);

public static class ProjectResourcePages
{
    public static bool TryCreate(IReadOnlyCollection<ProjectMaterialRow>? materials,
        IReadOnlyCollection<ProjectEquipmentRow> equipment, bool canSeeQuantities, IQueryCollection query,
        [NotNullWhen(true)] out ProjectResourceViewModel? result)
    {
        var balance = query["projectMaterialBalance"].ToString();
        var status = query["projectEquipmentStatus"].ToString();
        var category = query["projectEquipmentCategory"].ToString();
        if (balance is not ("" or "remaining" or "exhausted" or "over") ||
            status is not ("" or "using" or "returned") || !canSeeQuantities && balance != "")
        {
            result = null;
            return false;
        }
        PagedTableViewModel<ProjectMaterialRow>? materialPage = null;
        if (materials is not null)
        {
            var materialFilters = canSeeQuantities ? new[] {
                new TableFilter("projectMaterialBalance", "Tình trạng vật tư", balance,
                    [new("", "Tất cả tình trạng"), new("remaining", "Còn tại công trường"),
                     new("exhausted", "Đã dùng hết"), new("over", "Vượt mức xuất")]) } : [];
            var filtered = materials.Where(row => balance == "" || !row.UnitMismatch && row.Remaining.HasValue &&
                (balance == "remaining" && row.Remaining > 0 ||
                 balance == "exhausted" && row.Remaining == 0 || balance == "over" && row.Remaining < 0));
            if (!PagedTableViewModel<ProjectMaterialRow>.TryFromQuery(filtered, query, "projectMaterial",
                    "project-materials", row => [row.Code, row.Name, row.Unit, row.Category],
                    out materialPage, materialFilters))
            {
                result = null;
                return false;
            }
        }
        var categories = equipment.Select(row => row.Assignment.Equipment.Category)
            .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal)
            .OrderBy(value => value).Select(value => new TableFilterOption(value!, value!)).ToList();
        if (category.Length > 0 && !categories.Any(value => value.Value == category))
            categories.Add(new(category, category));
        var equipmentFilters = new[] {
            new TableFilter("projectEquipmentStatus", "Trạng thái sử dụng", status,
                [new("", "Tất cả trạng thái"), new("using", "Đang sử dụng"), new("returned", "Đã thu hồi")]),
            new TableFilter("projectEquipmentCategory", "Nhóm thiết bị", category,
                [new("", "Tất cả nhóm"), .. categories]) };
        var equipmentRows = equipment.Where(row =>
            (status == "" || row.Assignment.ReturnedAt.HasValue == (status == "returned")) &&
            (category == "" || row.Assignment.Equipment.Category == category));
        if (!PagedTableViewModel<ProjectEquipmentRow>.TryFromQuery(equipmentRows, query, "projectEquipment",
                "project-equipment", row => [row.Assignment.Equipment.EquipmentCode, row.Assignment.Equipment.Name,
                    row.Assignment.Equipment.Category, row.Assignment.AssignedTo.FullName], out var equipmentPage,
                equipmentFilters))
        {
            result = null;
            return false;
        }
        result = new(materialPage, equipmentPage, canSeeQuantities);
        return true;
    }
}
