using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services;

public static class EquipmentCategoryCatalog
{
    private static readonly string[] StandardCategories =
    [
        "Máy thi công nặng",
        "Máy trộn & bê tông",
        "Thiết bị đo đạc & kiểm định",
        "Dụng cụ cầm tay & điện",
        "Giàn giáo & cốp pha",
        "Thiết bị an toàn & hỗ trợ công trường"
    ];

    public static bool IsStandard(string? category) =>
        category is not null && StandardCategories.Contains(category, StringComparer.Ordinal);

    public static IReadOnlyList<EquipmentCategoryGroup> Groups(IEnumerable<Equipment> equipment)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var ungrouped = 0;
        foreach (var item in equipment)
        {
            if (string.IsNullOrWhiteSpace(item.Category))
                ungrouped++;
            else
                counts[item.Category] = counts.GetValueOrDefault(item.Category) + 1;
        }

        var names = StandardCategories.Concat(counts.Keys.OrderBy(name => name, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal);
        var groups = names.Select(name => new EquipmentCategoryGroup(name, counts.GetValueOrDefault(name))).ToList();
        if (ungrouped > 0) groups.Add(new EquipmentCategoryGroup(null, ungrouped));
        return groups;
    }

    public static IReadOnlyList<string> Options(IEnumerable<Equipment> equipment, params string?[] currentValues) =>
        Groups(equipment).Select(group => group.Name)
            .Concat(currentValues)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    public static bool Matches(string? category, string? selectedCategory, bool ungrouped) =>
        ungrouped ? string.IsNullOrWhiteSpace(category) :
        selectedCategory is null || string.Equals(category, selectedCategory, StringComparison.Ordinal);
}
