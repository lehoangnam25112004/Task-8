using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;
using Xunit.Abstractions;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12ProgressExportTests(ITestOutputHelper output)
{
    [Fact]
    public void LiveExportUsesCurrentMetadataAndPreservesDataInBothFormats()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var report = Snapshot(1, "=1+1").Payload.Projects.Single().Report;
        var export = new ProgressSnapshotExportService();
        var start = new DateTime(2026, 3, 1);
        var end = new DateTime(2026, 3, 3);
        var (xlsx, error) = export.ExportLive(report, start, end, "xlsx");
        Assert.Null(error);
        using var workbook = new XLWorkbook(new MemoryStream(xlsx!));
        var sheet = workbook.Worksheet("Tien do");
        Assert.Equal("Báo cáo tiến độ hiện hành", sheet.Cell(1, 1).GetString());
        Assert.Contains("01/03/2026", sheet.Cell(2, 1).GetString());
        Assert.Contains("03/03/2026", sheet.Cell(2, 1).GetString());
        Assert.Contains("Truy xuất lúc UTC", sheet.Cell(3, 1).GetString());
        Assert.Equal("=1+1", sheet.Cell(6, 3).GetString());
        Assert.True(sheet.Cell(6, 3).Style.IncludeQuotePrefix);
        var (pdf, pdfError) = export.ExportLive(report, start, end, "pdf");
        Assert.Null(pdfError);
        using var document = PdfDocument.Open(pdf!);
        Assert.Contains("Báo cáo tiến độ hiện hành", document.GetPage(1).Text);
        Assert.Contains("01/03/2026", document.GetPage(1).Text);
        Assert.Null(export.ExportLive(report, start, end, "csv").Data);
    }

    [Fact]
    public void XlsxPreservesAllRowsAndProtectsFormulaLikeText()
    {
        var snapshot = Snapshot(1, "  =1+1");
        var (data, error) = new ProgressSnapshotExportService().Export(snapshot, "xlsx");
        Assert.Null(error);
        Assert.NotNull(data);
        using var workbook = new XLWorkbook(new MemoryStream(data));
        var sheet = workbook.Worksheet("Tien do");
        Assert.Equal("  =1+1", sheet.Cell(6, 3).GetString());
        Assert.Equal(XLDataType.Text, sheet.Cell(6, 3).DataType);
        Assert.False(sheet.Cell(6, 3).HasFormula);
        Assert.True(sheet.Cell(6, 3).Style.IncludeQuotePrefix);
        Assert.Equal("50.25", sheet.Cell(6, 9).GetString());
    }

    [Fact]
    public void ExportRejectsRowsBeyondEachLimitWithoutProducingFile()
    {
        var export = new ProgressSnapshotExportService();
        var (xlsx, xlsxError) = export.Export(Snapshot(50001), "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
        var (pdf, pdfError) = export.Export(Snapshot(5001), "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
    }

    [Fact]
    public void ExportAcceptsExactRowLimits()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new ProgressSnapshotExportService();
        var (xlsx, xlsxError) = export.Export(Snapshot(50000), "xlsx");
        Assert.Null(xlsxError);
        Assert.NotNull(xlsx);
        using (var workbook = new XLWorkbook(new MemoryStream(xlsx)))
            Assert.Equal(50005, workbook.Worksheet("Tien do").LastRowUsed()!.RowNumber());
        var (pdf, pdfError) = export.Export(Snapshot(5000, "Công việc tiếng Việt"), "pdf");
        Assert.Null(pdfError);
        Assert.NotNull(pdf);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5));
    }

    [Fact]
    public void PdfContainsReportPeriodAndCorrectPaginationOnEveryPage()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var (data, error) = new ProgressSnapshotExportService().Export(Snapshot(120, "Công việc thử nghiệm"), "pdf");
        Assert.Null(error);
        Assert.NotNull(data);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(data, 0, 5));
        using var document = PdfDocument.Open(data);
        Assert.True(document.NumberOfPages > 1);
        output.WriteLine($"PDF actual pages: {document.NumberOfPages}; bytes: {data.Length}");
        for (var index = 1; index <= document.NumberOfPages; index++)
        {
            var pageText = document.GetPage(index).Text;
            Assert.Contains("Báo cáo tiến độ đã chốt", pageText);
            Assert.Contains("01/03/2026", pageText);
            Assert.Contains("03/03/2026", pageText);
            Assert.Contains($"Trang {index} / {document.NumberOfPages}", pageText);
        }
    }

    [Fact]
    public void PdfRejectsActualFileExceedingTwentyMebibytesWithoutReturningPartialData()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var source = Snapshot(1);
        var original = Assert.Single(Assert.Single(source.Payload.Projects).Report.Tasks);
        var random = new Random(12);
        var bytes = new byte[750];
        var tasks = new List<ProgressReportRow>();
        for (var index = 0; index < 3400; index++)
        {
            random.NextBytes(bytes);
            tasks.Add(original with { Title = Convert.ToBase64String(bytes) });
        }
        var report = new ProgressReportViewModel { ProjectCode = "PROJECT", Tasks = tasks };
        var snapshot = source with { Payload = new ProgressSnapshotPayload([new ProgressSnapshotProject(1, report)]) };
        var (data, error) = new ProgressSnapshotExportService().Export(snapshot, "pdf");
        Assert.Null(data);
        Assert.Contains("20 MiB", error);
    }

    [Fact]
    public void XlsxRejectsAFileExceedingTwentyMebibytesWithoutReturningPartialData()
    {
        var source = Snapshot(1);
        var original = Assert.Single(Assert.Single(source.Payload.Projects).Report.Tasks);
        var random = new Random(12);
        var bytes = new byte[22000];
        var tasks = new List<ProgressReportRow>();
        for (var index = 0; index < 1050; index++)
        {
            random.NextBytes(bytes);
            tasks.Add(original with { Title = Convert.ToBase64String(bytes) });
        }
        var report = new ProgressReportViewModel { ProjectCode = "PROJECT", Tasks = tasks };
        var snapshot = source with { Payload = new ProgressSnapshotPayload([new ProgressSnapshotProject(1, report)]) };
        var (data, error) = new ProgressSnapshotExportService().Export(snapshot, "xlsx");
        Assert.Null(data);
        Assert.Contains("20 MiB", error);
    }

    private static ProgressSnapshotRead Snapshot(int count, string title = "Task")
    {
        var task = new ProgressReportRow(1, title, "1.1", new DateTime(2026, 3, 1),
            new DateTime(2026, 3, 3), null, null, TaskStatus.InProgress, 50.25m, Guid.NewGuid());
        var report = new ProgressReportViewModel { ProjectCode = "PROJECT", Tasks = Enumerable.Repeat(task, count).ToArray() };
        return new ProgressSnapshotRead(1, new DateTime(2026, 2, 28, 17, 0, 0),
            new DateTime(2026, 3, 3, 17, 0, 0), new DateTime(2026, 3, 4), "PM", null,
            Guid.NewGuid(), false, true, new ProgressSnapshotPayload([new ProgressSnapshotProject(1, report)]));
    }
}
