using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class MaintenanceReportExportService
{
    private const long MaxBytes = 20L * 1024 * 1024;
    private static readonly string[] Headers = ["Ngày thực hiện", "Mã thiết bị", "Thiết bị", "Loại bảo trì", "Chi phí tham chiếu", "Tiền tệ"];

    public (byte[]? Data, string? Error) Export(CostReportViewModel report, string format)
    {
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var limit = format == "xlsx" ? 50000 : 5000;
        if (report.Maintenance.Count > limit)
            return (null, $"Báo cáo có {report.Maintenance.Count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        if (format == "xlsx" && report.Maintenance.Any(item => !Task12ExcelPrecision.CanRepresent(item.Cost)))
            return (null, Task12ExcelPrecision.Error);
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(report, stream);
        else WritePdf(report, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static string Period(CostReportViewModel report) =>
        $"Kỳ UTC+07: {report.StartDate:dd/MM/yyyy} – {report.EndDate:dd/MM/yyyy}";

    private static string[] Values(CostReportViewModel report, CostReportMaintenance item) =>
    [
        item.PerformedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        item.EquipmentCode, item.EquipmentName, ConstructionProjectManagement.Helpers.UiDisplay.Category(item.MaintenanceType),
        item.Cost.ToString(CultureInfo.InvariantCulture), report.CurrencyCode
    ];

    private static void WriteXlsx(CostReportViewModel report, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Bao tri");
        sheet.Cell(1, 1).Value = "Chi phí bảo trì tham chiếu - " + report.ProjectCode;
        sheet.Cell(2, 1).Value = Period(report);
        sheet.Cell(3, 1).Value = $"Truy xuất lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không cộng vào chi phí dự án hoặc chênh lệch.";
        sheet.Cell(4, 1).Value = "Ngày thực hiện theo ngày địa phương TASK-09.";
        for (var i = 0; i < Headers.Length; i++) sheet.Cell(5, i + 1).Value = Headers[i];
        sheet.Row(5).Style.Font.Bold = true;
        var row = 6;
        foreach (var item in report.Maintenance)
        {
            var values = Values(report, item);
            for (var i = 0; i < values.Length; i++)
                if (i == 4) sheet.Cell(row, i + 1).Value = item.Cost;
                else sheet.Cell(row, i + 1).Value = ProgressSnapshotExportService.SafeText(values[i]);
            row++;
        }
        sheet.SheetView.FreezeRows(5);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(CostReportViewModel report, Stream stream)
    {
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text("Chi phí bảo trì tham chiếu - " + report.ProjectCode).FontSize(14).SemiBold();
                column.Item().Text(Period(report));
                column.Item().Text($"Truy xuất lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không cộng vào chi phí dự án hoặc chênh lệch.");
                column.Item().Text("Ngày thực hiện theo ngày địa phương TASK-09.");
            });
            page.Content().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(2);
                    columns.RelativeColumn(2); columns.RelativeColumn(1); columns.RelativeColumn(1);
                });
                table.Header(header =>
                {
                    foreach (var title in Headers) header.Cell().BorderBottom(1).Padding(2).Text(title).SemiBold();
                });
                foreach (var item in report.Maintenance)
                    foreach (var value in Values(report, item)) table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
            });
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Trang "); text.CurrentPageNumber(); text.Span(" / "); text.TotalPages();
            });
        })).GeneratePdf(stream);
    }
}
