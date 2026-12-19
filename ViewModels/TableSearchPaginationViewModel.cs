using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.ViewModels;

public sealed record TableFilterOption(string Value, string Label);

public sealed record TableFilter(string Name, string Label, string? Value,
    IReadOnlyCollection<TableFilterOption> Options)
{
    public static TableFilter FromValues(string name, string label, string? selected, IEnumerable<string> values,
        Func<string, string>? displayName = null)
    {
        var options = values.Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToList();
        if (!string.IsNullOrEmpty(selected) && !options.Contains(selected, StringComparer.Ordinal)) options.Add(selected);
        return new TableFilter(name, label, selected,
            new[] { new TableFilterOption("", $"Tất cả {label.ToLowerInvariant()}") }
                .Concat(options.Select(value => new TableFilterOption(value, displayName?.Invoke(value) ?? value))).ToArray());
    }
}

public sealed record TableCheckboxFilter(string Name, string Label, bool IsChecked);

public sealed class TableSearchPaginationViewModel
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public string? Keyword { get; init; }
    public string KeywordName { get; init; } = "keyword";
    public string PageName { get; init; } = "page";
    public string? FormId { get; init; }
    public string? QueryPrefix { get; init; }
    public IReadOnlyCollection<string> PrefixQueryNames { get; init; } = [];
    public IReadOnlyCollection<string> ResetPageNames { get; init; } = [];
    public IReadOnlyCollection<string> ResetFilterNames { get; init; } = [];
    public IReadOnlyCollection<TableFilter> Filters { get; init; } = [];
    public IReadOnlyCollection<TableCheckboxFilter> CheckboxFilters { get; init; } = [];
    public string SearchPlaceholder { get; init; } = "Tìm kiếm";
    public string? Fragment { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
    public int FirstItem => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItem => Math.Min(TotalCount, Page * PageSize);

    public KeyValuePair<string, string?>[] PreservedQuery(IQueryCollection requestQuery)
    {
        var prefix = QueryPrefix ?? "";
        return requestQuery.SelectMany(entry =>
        {
            var key = PrefixQueryNames.Contains(entry.Key, StringComparer.OrdinalIgnoreCase)
                ? prefix + entry.Key : entry.Key;
            if (!string.Equals(key, entry.Key, StringComparison.OrdinalIgnoreCase) && requestQuery.ContainsKey(key))
                return Array.Empty<KeyValuePair<string, string?>>();
            return entry.Value.Select(value => new KeyValuePair<string, string?>(key, value));
        }).Where(entry => !string.Equals(entry.Key, KeywordName, StringComparison.OrdinalIgnoreCase) &&
                          !string.Equals(entry.Key, PageName, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
