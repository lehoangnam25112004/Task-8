using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12CostSnapshotExportTests
{
    [Fact]
    public void CountsLogicalRowsAcrossProjectsAndRejectsOversizedFiles()
    {
        var export = new CostSnapshotExportService();
        var category = new CostReportCategory("Category", 1, 1);
        CostSnapshotProjectRead Project(int id, int count) => new(id, $"P{id}", new CostReportViewModel
        {
            ProjectId = id, ProjectCode = $"P{id}", Categories = Enumerable.Repeat(category, count).ToArray()
        }, null);
        CostSnapshotRead Snapshot(int first, int second) => new(1, DateTime.UtcNow, DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow, "PM", null, Guid.NewGuid(), false, true, [Project(1, first), Project(2, second)]);
        var (pdf, pdfError) = export.Export(Snapshot(2500, 2495), "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
        var (xlsx, xlsxError) = export.Export(Snapshot(25000, 24995), "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
    }

    [Fact]
    public void RejectsUnrepresentableDecimalInsteadOfRoundingXlsx()
    {
        var client = new CostSnapshotClientReport("P", "VND", DateTime.UtcNow, 1.234567890123456789m, null, null);
        var snapshot = new CostSnapshotRead(1, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), DateTime.UtcNow,
            "PM", DateTime.UtcNow, Guid.NewGuid(), false, true, [new(1, "P", null, client)]);
        var (data, error) = new CostSnapshotExportService().Export(snapshot, "xlsx");
        Assert.Null(data);
        Assert.Contains("15 chữ số", error);
    }
}
