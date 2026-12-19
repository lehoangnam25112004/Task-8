using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12HandoverExportTests
{
    [Fact]
    public void ExportsAllPermittedTablesAndNumericQuantity()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new HandoverReportExportService();
        var report = Report(1);
        var (xlsx, error) = export.Export(report, Start, End, "xlsx");
        Assert.Null(error);
        using var workbook = new XLWorkbook(new MemoryStream(xlsx!));
        var sheet = workbook.Worksheet("Ban giao");
        Assert.Equal(8, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal("=unsafe", sheet.Cell(6, 3).GetString());
        Assert.True(sheet.Cell(6, 3).Style.IncludeQuotePrefix);
        Assert.False(sheet.Cell(6, 3).HasFormula);
        Assert.Equal(XLDataType.Number, sheet.Cell(6, 6).DataType);
        Assert.Equal(12.25m, sheet.Cell(6, 6).GetValue<decimal>());
        Assert.Equal("Danh sách kiểm tra", sheet.Cell(7, 1).GetString());
        Assert.Equal("Tài liệu", sheet.Cell(8, 1).GetString());
        var (pdf, pdfError) = export.Export(report, Start, End, "pdf");
        Assert.Null(pdfError);
        using var document = PdfDocument.Open(pdf!);
        Assert.Contains("Báo cáo bàn giao", document.GetPage(1).Text);
        Assert.Contains("12.25", document.GetPage(1).Text);
    }

    [Fact]
    public void RejectsExcessRowsAndUnrepresentableQuantity()
    {
        var export = new HandoverReportExportService();
        var (pdf, pdfError) = export.Export(Report(4998), Start, End, "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
        var (xlsx, xlsxError) = export.Export(Report(49998), Start, End, "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
        var (precision, precisionError) = export.Export(Report(1, 1234567890123456.78m), Start, End, "xlsx");
        Assert.Null(precision);
        Assert.Contains("15 chữ số", precisionError);
    }

    private static readonly DateTime Start = new(2026, 3, 1);
    private static readonly DateTime End = new(2026, 3, 3);

    private static HandoverReportViewModel Report(int items, decimal quantity = 12.25m)
    {
        var item = new HandoverItemInput { ItemDescription = "=unsafe", Unit = "m", DeliveredQuantity = quantity };
        var handover = new HandoverReadViewModel
        {
            Title = "H", HandoverDate = Start, Status = HandoverStatus.Accepted,
            Items = Enumerable.Repeat(item, items).ToList(),
            Checklist = [new HandoverChecklistReadViewModel(1, "Check", ChecklistDomain.General, true,
                ChecklistCheckStatus.Passed, null, null, false)],
            Documents = [new Task12DocumentReference(1, 2, "Evidence")]
        };
        return new HandoverReportViewModel { ProjectCode = "PROJECT", RetrievedAtUtc = End, Handovers = [handover] };
    }
}
