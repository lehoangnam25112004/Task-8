using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.Tests;

public sealed class PagedTableTests
{
    [Fact]
    public void FiltersVisibleRowsBeforePagingAndClampsPage()
    {
        var rows = Enumerable.Range(0, 27).Select(i => i < 25 ? $"HỒ SƠ {i:00}" : $"Other {i}").ToArray();
        var result = PagedTableViewModel<string>.FromVisible(rows, "hồ sơ", 99, row => [row]);

        Assert.Equal(25, result.Pagination.TotalCount);
        Assert.Equal(2, result.Pagination.Page);
        Assert.Equal(5, result.Items.Count);
        Assert.Equal(25, PagedTableViewModel<string>.FromVisible(rows, "ho\u0302\u0300 so\u031b", 1, row => [row]).Pagination.TotalCount);
        Assert.Equal(0, PagedTableViewModel<string>.FromVisible(rows, "không khớp", 1, row => [row]).Pagination.TotalCount);
    }

    [Fact]
    public void QueryPagingUsesIndependentNamesAndRejectsInvalidPage()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?firstKeyword=alpha&firstPage=2&secondKeyword=beta&secondPage=1");
        var items = Enumerable.Range(0, 25).Select(i => "alpha " + i).Append("beta").ToArray();
        Assert.True(PagedTableViewModel<string>.TryFromQuery(items, context.Request.Query, "first", "first",
            row => [row], out var first));
        Assert.True(PagedTableViewModel<string>.TryFromQuery(items, context.Request.Query, "second", "second",
            row => [row], out var second));
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(5, first.Items.Count);
        Assert.Single(second.Items);
        Assert.Equal("firstPage", first.Pagination.PageName);
        Assert.Equal("secondKeyword", second.Pagination.KeywordName);

        context.Request.QueryString = new QueryString("?firstPage=invalid");
        Assert.False(PagedTableViewModel<string>.TryFromQuery(items, context.Request.Query, "first", "first",
            row => [row], out _));
    }
}
