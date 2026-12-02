using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class ResourceReportExportService
{
    private const long MaxBytes = 20L * 1024 * 1024;
    private static readonly string[] Headers = ["Bảng", "Nguồn", "Nội dung", "Đơn vị", "Định lượng", "Ngày / khoảng thời gian"];

    public (byte[]? Data, string? Error) Export(ResourceReportViewModel report, DateTime start, DateTime end, string format)
    {
        return ExportReports([report], start, end, format, false);
    }

    public (byte[]? Data, string? Error) ExportSnapshot(ResourceSnapshotRead snapshot, string format)
    {
        return ExportReports(snapshot.Projects.Select(x => x.Report).ToArray(),
            snapshot.StartUtc.AddHours(7), snapshot.EndUtc.AddHours(7).AddDays(-1), format, true);
    }

    private static (byte[]? Data, string? Error) ExportReports(IReadOnlyList<ResourceReportViewModel> reports,
        DateTime start, DateTime end, string format, bool snapshot)
    {
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var count = reports.Sum(report => (long)report.Rows.Count + report.Totals.Count + report.EquipmentAssignments.Count);
        var limit = format == "xlsx" ? 50000 : 5000;
        if (count > limit) return (null, $"Báo cáo có {count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        if (format == "xlsx" && reports.Any(report =>
            report.Rows.Any(row => !Task12ExcelPrecision.CanRepresent(row.Quantity)) ||
            report.Totals.Any(row => !Task12ExcelPrecision.CanRepresent(row.Quantity))))
            return (null, Task12ExcelPrecision.Error);
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(reports, start, end, snapshot, stream);
        else WritePdf(reports, start, end, snapshot, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static IEnumerable<(string[] Values, decimal? Quantity)> Rows(ResourceReportViewModel report)
    {
        foreach (var total in report.Totals)
            yield return (["Tổng", total.Source, total.Name, total.Unit, Number(total.Quantity), ""], total.Quantity);
        foreach (var row in report.Rows)
            yield return (["Dòng dữ liệu", row.Source, row.Name, row.Unit, Number(row.Quantity),
                row.Date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)], row.Quantity);
        foreach (var assignment in report.EquipmentAssignments)
            yield return (["Thiết bị bàn giao", "", assignment.Equipment, "", "",
                $"{Date(assignment.HandedOverAtUtc)} – {(assignment.ReturnedAtUtc.HasValue ? Date(assignment.ReturnedAtUtc.Value) : "Chưa thu hồi")}"], null);
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Date(DateTime value) => value.AddHours(7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static string Period(DateTime start, DateTime end) => $"Kỳ UTC+07: {start:dd/MM/yyyy} – {end:dd/MM/yyyy}";

    private static void WriteXlsx(IReadOnlyList<ResourceReportViewModel> reports, DateTime start, DateTime end, bool snapshot, Stream stream)
    {
        using var workbook = new XLWorkbook();
        for (var index = 0; index < reports.Count; index++)
        {
        var report = reports[index];
        var sheet = workbook.Worksheets.Add(index == 0 ? "Nguon luc" : $"Du an {index + 1}");
        sheet.Cell(1, 1).Value = "Báo cáo nguồn lực - " + report.ProjectCode;
        sheet.Cell(2, 1).Value = Period(start, end);
        sheet.Cell(3, 1).Value = $"{(snapshot ? "Chốt trạng thái" : "Truy xuất")} lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        sheet.Cell(4, 1).Value = "Lượt người theo nhật ký không phải số người duy nhất; số liệu nhật ký và phiếu kho không cộng chung.";
        for (var i = 0; i < Headers.Length; i++) sheet.Cell(5, i + 1).Value = Headers[i];
        sheet.Row(5).Style.Font.Bold = true;
        var row = 6;
        foreach (var entry in Rows(report))
        {
            for (var i = 0; i < entry.Values.Length; i++)
                if (i == 4 && entry.Quantity.HasValue) sheet.Cell(row, i + 1).Value = entry.Quantity.Value;
                else sheet.Cell(row, i + 1).Value = ProgressSnapshotExportService.SafeText(entry.Values[i]);
            row++;
        }
        sheet.SheetView.FreezeRows(5);
        }
        workbook.SaveAs(stream);
    }

    private static void WritePdf(IReadOnlyList<ResourceReportViewModel> reports, DateTime start, DateTime end, bool snapshot, Stream stream)
    {
        Document.Create(document =>
        {
            foreach (var report in reports)
            document.Page(page =>
            {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text("Báo cáo nguồn lực - " + report.ProjectCode).FontSize(14).SemiBold();
                column.Item().Text(Period(start, end));
                column.Item().Text($"{(snapshot ? "Chốt trạng thái" : "Truy xuất")} lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
                column.Item().Text("Lượt người theo nhật ký không phải số người duy nhất; số liệu nhật ký và phiếu kho không cộng chung.");
            });
            page.Content().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(2);
                    columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(2);
                });
                table.Header(header =>
                {
                    foreach (var title in Headers) header.Cell().BorderBottom(1).Padding(2).Text(title).SemiBold();
                });
                foreach (var entry in Rows(report))
                    foreach (var value in entry.Values) table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
            });
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Trang "); text.CurrentPageNumber(); text.Span(" / "); text.TotalPages();
            });
            });
        }).GeneratePdf(stream);
    }
}
