using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12QualityExportTests
{
    [Fact]
    public void ExportsEveryQualityTableAndEscapesFormulaLikeText()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new QualitySnapshotExportService();
        var snapshot = Snapshot(1, "=1+1");
        var (xlsx, error) = export.Export(snapshot, "xlsx");
        Assert.Null(error);
        using var workbook = new XLWorkbook(new MemoryStream(xlsx!));
        var sheet = workbook.Worksheet("Chat luong");
        Assert.Equal(8, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal("=1+1", sheet.Cell(5, 4).GetString());
        Assert.False(sheet.Cell(5, 4).HasFormula);
        Assert.True(sheet.Cell(5, 4).Style.IncludeQuotePrefix);
        Assert.Equal("RFI", sheet.Cell(6, 2).GetString());
        Assert.Equal("Kiểm tra mới nhất", sheet.Cell(7, 2).GetString());
        Assert.Equal("Lịch sử kiểm tra", sheet.Cell(8, 2).GetString());
        var (pdf, pdfError) = export.Export(snapshot, "pdf");
        Assert.Null(pdfError);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdf!, 0, 5));
    }

    [Fact]
    public void CountsAllLogicalTablesWhenEnforcingLimits()
    {
        var export = new QualitySnapshotExportService();
        var (pdf, pdfError) = export.Export(Snapshot(4998), "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
        var (xlsx, xlsxError) = export.Export(Snapshot(49998), "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
    }

    private static QualitySnapshotRead Snapshot(int incidents, string title = "Incident")
    {
        var now = new DateTime(2026, 3, 2);
        var incident = new QualityIncidentRow(1, title, now, IncidentStatus.Open, Guid.NewGuid());
        var inspection = new QualityInspectionRow(1, now, InspectionResult.Passed, Guid.NewGuid());
        var report = new QualityReportViewModel
        {
            ProjectCode = "PROJECT",
            Incidents = Enumerable.Repeat(incident, incidents).ToArray(),
            Rfis = [new QualityRfiRow(1, "RFI", now, RfiStatus.Open, Guid.NewGuid())],
            Inspections = [new QualityInspectionGroup(1, "Task", true, inspection, [inspection])]
        };
        return new QualitySnapshotRead(1, now.AddDays(-1), now.AddDays(1), now, "PM", null,
            Guid.NewGuid(), false, [new QualitySnapshotProjectRead(1, report)]);
    }
}
