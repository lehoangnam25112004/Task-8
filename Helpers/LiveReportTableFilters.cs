using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.Helpers;

public static class LiveReportTableFilters
{
    public const string NoWbsValue = "__without_wbs__";
    public const string HasWbsValue = "__with_wbs__";

    public static TableFilter Wbs(IQueryCollection query, string name, IEnumerable<string?> codes)
    {
        var selected = query[name].ToString();
        if (name == "cancelledWbs")
            selected = selected switch { "none" => NoWbsValue, "linked" => HasWbsValue, _ => selected };
        var options = codes.Where(code => !string.IsNullOrWhiteSpace(code)).Distinct(StringComparer.Ordinal)
            .OrderBy(code => code, StringComparer.CurrentCulture)
            .Select(code => new TableFilterOption(code!, code!)).ToList();
        if (selected == NoWbsValue)
            options.Add(new TableFilterOption(NoWbsValue, "Không có WBS"));
        else if (selected == HasWbsValue)
            options.Add(new TableFilterOption(HasWbsValue, "Có WBS"));
        else if (!string.IsNullOrEmpty(selected) && options.All(option => option.Value != selected))
            options.Add(new TableFilterOption(selected, selected));
        options.Insert(0, new TableFilterOption("", "Tất cả WBS"));
        if (options.All(option => option.Value != NoWbsValue))
            options.Add(new TableFilterOption(NoWbsValue, "Không có WBS"));
        return new TableFilter(name, "WBS", selected, options);
    }

    public static bool MatchesWbs(TableFilter filter, string? code)
    {
        if (string.IsNullOrEmpty(filter.Value)) return true;
        return filter.Value switch
        {
            NoWbsValue => string.IsNullOrEmpty(code),
            HasWbsValue => !string.IsNullOrEmpty(code),
            _ => string.Equals(filter.Value, code, StringComparison.Ordinal)
        };
    }

    public static TableFilter FromRows<T>(IQueryCollection query, string name, string label,
        IEnumerable<T> rows, Func<T, string?> value, Func<T, string>? display = null)
    {
        var selected = query[name].ToString();
        var options = rows.Select(row => (Value: value(row), Label: display?.Invoke(row) ?? value(row)))
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .Select(item => new TableFilterOption(item.Value!, item.Label ?? item.Value!))
            .DistinctBy(item => item.Value).OrderBy(item => item.Label, StringComparer.CurrentCulture).ToList();
        if (!string.IsNullOrEmpty(selected) && options.All(option => option.Value != selected))
            options.Add(new TableFilterOption(selected, selected));
        options.Insert(0, new TableFilterOption("", $"Tất cả {label.ToLowerInvariant()}"));
        return new TableFilter(name, label, selected, options);
    }

    public static TableFilter Fixed(IQueryCollection query, string name, string label, params TableFilterOption[] options)
    {
        var selected = query[name].ToString();
        var items = new List<TableFilterOption> { new("", $"Tất cả {label.ToLowerInvariant()}") };
        items.AddRange(options);
        if (!string.IsNullOrEmpty(selected) && items.All(option => option.Value != selected))
            items.Add(new TableFilterOption(selected, selected));
        return new TableFilter(name, label, selected, items);
    }

    public static bool Matches(TableFilter filter, string? value) =>
        string.IsNullOrEmpty(filter.Value) || string.Equals(filter.Value, value, StringComparison.Ordinal);

    public static string Completion(decimal percent) => percent switch
    {
        0 => "zero",
        > 0 and < 100 => "partial",
        100 => "complete",
        _ => "other"
    };

}
