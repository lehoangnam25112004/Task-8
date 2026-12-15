using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.ViewModels;

public sealed class PagedTableViewModel<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required TableSearchPaginationViewModel Pagination { get; init; }

    public static bool TryFromQuery(IEnumerable<T> visible, IQueryCollection query, string prefix,
        string fragment, Func<T, IEnumerable<string?>> searchableFields,
        [NotNullWhen(true)] out PagedTableViewModel<T>? result, IReadOnlyCollection<TableFilter>? filters = null)
    {
        var pageName = prefix + "Page";
        var keywordName = prefix + "Keyword";
        var page = 1;
        if (query.TryGetValue(pageName, out var value) &&
            (!int.TryParse(value.ToString(), out page) || page < 1))
        {
            result = null;
            return false;
        }
        result = FromVisible(visible, query[keywordName].ToString(), page, searchableFields, keywordName, pageName, fragment, filters);
        return true;
    }

    public static PagedTableViewModel<T> FromVisible(
        IEnumerable<T> visible, string? keyword, int page, Func<T, IEnumerable<string?>> searchableFields,
        string keywordName = "keyword", string pageName = "page", string? fragment = null,
        IReadOnlyCollection<TableFilter>? filters = null, IReadOnlyCollection<string>? resetFilterNames = null)
    {
        const int pageSize = 20;
        var term = keyword?.Trim().Normalize();
        var items = string.IsNullOrEmpty(term)
            ? visible.ToArray()
            : visible.Where(item => searchableFields(item).Any(field =>
                field?.Normalize().Contains(term, StringComparison.OrdinalIgnoreCase) == true)).ToArray();
        var currentPage = Math.Clamp(page, 1, Math.Max(1, (items.Length + pageSize - 1) / pageSize));
        return new PagedTableViewModel<T>
        {
            Items = items.Skip((currentPage - 1) * pageSize).Take(pageSize).ToArray(),
            Pagination = new() { Page = currentPage, PageSize = pageSize, TotalCount = items.Length, Keyword = keyword,
                KeywordName = keywordName, PageName = pageName, Fragment = fragment, Filters = filters ?? [],
                ResetFilterNames = resetFilterNames ?? [] }
        };
    }
}
