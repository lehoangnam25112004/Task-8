using ClosedXML.Excel;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12ResourceExportTests
{
    [Fact]
    public void ExportsEveryTableAndPreservesValuesAndFormulaSafety()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new ResourceReportExportService();
        var report = Report(1);
        var (xlsx, error) = export.Export(report, Start, End, "xlsx");
        Assert.Null(error);
        using var workbook = new XLWorkbook(new MemoryStream(xlsx!));
        var sheet = workbook.Worksheet("Nguon luc");
        Assert.Equal(8, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal(12.3456m, sheet.Cell(7, 5).GetValue<decimal>());
        Assert.Equal(XLDataType.Number, sheet.Cell(7, 5).DataType);
        Assert.Equal("=unsafe", sheet.Cell(7, 3).GetString());
        Assert.False(sheet.Cell(7, 3).HasFormula);
        Assert.True(sheet.Cell(7, 3).Style.IncludeQuotePrefix);
        Assert.Equal("Thiết bị bàn giao", sheet.Cell(8, 1).GetString());
        var (pdf, pdfError) = export.Export(report, Start, End, "pdf");
        Assert.Null(pdfError);
        using var document = PdfDocument.Open(pdf!);
        var text = document.GetPage(1).Text;
        Assert.Contains("Báo cáo nguồn lực", text);
        Assert.Contains("01/03/2026", text);
        Assert.Contains("12.3456", text);
    }

    [Fact]
    public void RejectsUnrepresentableQuantityWithoutReturningXlsx()
    {
        var (data, error) = new ResourceReportExportService().Export(Report(1, 1.234567890123456789m), Start, End, "xlsx");
        Assert.Null(data);
        Assert.Contains("15 chữ số", error);
    }

    [Fact]
    public void CountsEveryTableAndRejectsExcessWithoutFile()
    {
        var export = new ResourceReportExportService();
        var (pdf, pdfError) = export.Export(Report(4999), Start, End, "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
        var (xlsx, xlsxError) = export.Export(Report(49999), Start, End, "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
    }

    [Fact]
    public void SnapshotExportsAllProjectsAndEnforcesAggregateRowLimits()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new ResourceReportExportService();
        var snapshot = Snapshot(Report(1), Report(1));
        var (xlsx, error) = export.ExportSnapshot(snapshot, "xlsx");
        Assert.Null(error);
        using (var workbook = new XLWorkbook(new MemoryStream(xlsx!)))
        {
            Assert.Equal(2, workbook.Worksheets.Count);
            Assert.Equal("=unsafe", workbook.Worksheet("Nguon luc").Cell(7, 3).GetString());
            Assert.Equal("=unsafe", workbook.Worksheet("Du an 2").Cell(7, 3).GetString());
        }
        var (pdf, pdfError) = export.ExportSnapshot(snapshot, "pdf");
        Assert.Null(pdfError);
        using (var document = PdfDocument.Open(pdf!))
            Assert.Equal(2, document.NumberOfPages);
        var (oversizedPdf, oversizedPdfError) = export.ExportSnapshot(Snapshot(Report(2500), Report(2497)), "pdf");
        Assert.Null(oversizedPdf);
        Assert.Contains("5000", oversizedPdfError);
        var (oversizedXlsx, oversizedXlsxError) = export.ExportSnapshot(Snapshot(Report(25000), Report(24997)), "xlsx");
        Assert.Null(oversizedXlsx);
        Assert.Contains("50000", oversizedXlsxError);
    }

    private static ResourceSnapshotRead Snapshot(ResourceReportViewModel first, ResourceReportViewModel second) =>
        new(1, Start.AddHours(-7), End.AddDays(1).AddHours(-7), End, "PM", null,
            Guid.NewGuid(), false, true, [new(1, first), new(2, second)]);

    private static readonly DateTime Start = new(2026, 3, 1);
    private static readonly DateTime End = new(2026, 3, 3);

    private static ResourceReportViewModel Report(int rows, decimal quantity = 12.3456m)
    {
        var row = new ResourceQuantityRow("Nhật ký vật tư", "=unsafe", "kg", quantity, Start);
        return new ResourceReportViewModel
        {
            ProjectCode = "PROJECT", RetrievedAtUtc = End,
            Rows = Enumerable.Repeat(row, rows).ToArray(),
            Totals = [new ResourceQuantityTotal("Nhật ký vật tư", "=unsafe", "kg", quantity)],
            EquipmentAssignments = [new ResourceEquipmentAssignmentRow("Crane", Start, null)]
        };
    }
}
