using ClosedXML.Excel;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12MaintenanceExportTests
{
    [Fact]
    public void ExportsExactMoneyAsNumberAndPreventsFormulaInjection()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var export = new MaintenanceReportExportService();
        var report = Report(1, 1234567890123.45m);
        var (xlsx, error) = export.Export(report, "xlsx");
        Assert.Null(error);
        using var workbook = new XLWorkbook(new MemoryStream(xlsx!));
        var sheet = workbook.Worksheet("Bao tri");
        Assert.Equal(1234567890123.45m, sheet.Cell(6, 5).GetValue<decimal>());
        Assert.Equal(XLDataType.Number, sheet.Cell(6, 5).DataType);
        Assert.Equal("=device", sheet.Cell(6, 3).GetString());
        Assert.False(sheet.Cell(6, 3).HasFormula);
        Assert.True(sheet.Cell(6, 3).Style.IncludeQuotePrefix);
        var (pdf, pdfError) = export.Export(report, "pdf");
        Assert.Null(pdfError);
        using var document = PdfDocument.Open(pdf!);
        var text = document.GetPage(1).Text;
        Assert.Contains("Chi phí bảo trì tham chiếu", text);
        Assert.Contains("01/03/2026", text);
        Assert.Contains("1234567890123.45", text);
        Assert.Contains("VND", text);
    }

    [Fact]
    public void RejectsUnrepresentableDecimalOnlyInXlsx()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var report = Report(1, 1234567890123456.78m);
        var export = new MaintenanceReportExportService();
        var (xlsx, error) = export.Export(report, "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("15 chữ số", error);
        var (pdf, pdfError) = export.Export(report, "pdf");
        Assert.Null(pdfError);
        using var document = PdfDocument.Open(pdf!);
        Assert.Contains("1234567890123456.78", document.GetPage(1).Text);
    }

    [Theory]
    [InlineData("123456789012345", true)]
    [InlineData("1234567890123456", false)]
    [InlineData("1000000000000000", true)]
    [InlineData("0.000123456789012345", true)]
    [InlineData("0.0001234567890123456", false)]
    public void XlsxEnforcesFifteenSignificantDigits(string text, bool permitted)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var (data, error) = new MaintenanceReportExportService().Export(Report(1, amount), "xlsx");
        Assert.Equal(permitted, data is not null);
        if (permitted)
        {
            Assert.Null(error);
            using var workbook = new XLWorkbook(new MemoryStream(data!));
            Assert.Equal(amount, workbook.Worksheet("Bao tri").Cell(6, 5).GetValue<decimal>());
        }
        else Assert.Contains("15 chữ số", error);
    }

    [Fact]
    public void RejectsExcessLogicalRowsAndInvalidFormatWithoutFile()
    {
        var export = new MaintenanceReportExportService();
        var (xlsx, xlsxError) = export.Export(Report(50001), "xlsx");
        Assert.Null(xlsx);
        Assert.Contains("50000", xlsxError);
        var (pdf, pdfError) = export.Export(Report(5001), "pdf");
        Assert.Null(pdf);
        Assert.Contains("5000", pdfError);
        var (invalid, invalidError) = export.Export(Report(1), "csv");
        Assert.Null(invalid);
        Assert.NotNull(invalidError);
    }

    private static CostReportViewModel Report(int count, decimal amount = 72.25m)
    {
        var item = new CostReportMaintenance(1, "EQ1", "=device", "Repair",
            new DateTime(2026, 3, 3, 23, 59, 59), amount);
        return new CostReportViewModel
        {
            ProjectId = 1, ProjectCode = "PROJECT", CurrencyCode = "VND",
            StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3),
            RetrievedAtUtc = new DateTime(2026, 3, 4), Maintenance = Enumerable.Repeat(item, count).ToArray()
        };
    }
}
