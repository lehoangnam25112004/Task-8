using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using ConstructionProjectManagement.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class HandoverReportExportService
{
    private const long MaxBytes = 20L * 1024 * 1024;
    private static readonly string[] Headers = ["Loại dòng", "Hồ sơ", "Nội dung", "Trạng thái / thông tin", "Đơn vị", "Định lượng"];

    public (byte[]? Data, string? Error) Export(HandoverReportViewModel report, DateTime start, DateTime end, string format)
    {
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var count = report.Handovers.Sum(entry => 1L + entry.Items.Count + entry.Checklist.Count + entry.Documents.Count);
        var limit = format == "xlsx" ? 50000 : 5000;
        if (count > limit) return (null, $"Báo cáo có {count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        if (format == "xlsx" && report.Handovers.SelectMany(x => x.Items)
            .Any(item => item.DeliveredQuantity.HasValue && !Task12ExcelPrecision.CanRepresent(item.DeliveredQuantity.Value)))
            return (null, Task12ExcelPrecision.Error);
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(report, start, end, stream);
        else WritePdf(report, start, end, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static IEnumerable<(string[] Values, decimal? Quantity)> Rows(HandoverReportViewModel report)
    {
        foreach (var handover in report.Handovers)
        {
            var status = handover.Status?.DisplayName() ?? (handover.IsConfirmed ? "Dữ liệu cũ (đã xác nhận)" : "Dữ liệu cũ (chưa xác nhận)");
            yield return (["Hồ sơ", handover.Title, handover.HandoverDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                $"{handover.HandoverType.DisplayName()} – {status}", "", ""], null);
            foreach (var item in handover.Items)
                yield return (["Phạm vi", handover.Title, item.ItemDescription, "", item.Unit ?? "",
                    item.DeliveredQuantity?.ToString(CultureInfo.InvariantCulture) ?? ""], item.DeliveredQuantity);
            foreach (var check in handover.Checklist)
                yield return (["Danh sách kiểm tra", handover.Title, check.Title, $"{check.Domain.DisplayName()} – {check.Status.DisplayName()}", "", ""], null);
            foreach (var document in handover.Documents)
                yield return (["Tài liệu", handover.Title, ConstructionProjectManagement.Helpers.UiDisplay.DocumentRole(document.Role),
                    $"Tài liệu {document.DocumentId} – phiên bản {document.VersionId}", "", ""], null);
        }
    }

    private static string Period(DateTime start, DateTime end) => $"Kỳ UTC+07: {start:dd/MM/yyyy} – {end:dd/MM/yyyy}";

    private static void WriteXlsx(HandoverReportViewModel report, DateTime start, DateTime end, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Ban giao");
        sheet.Cell(1, 1).Value = "Báo cáo bàn giao - " + report.ProjectCode;
        sheet.Cell(2, 1).Value = Period(start, end);
        sheet.Cell(3, 1).Value = $"Truy xuất lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        for (var i = 0; i < Headers.Length; i++) sheet.Cell(4, i + 1).Value = Headers[i];
        sheet.Row(4).Style.Font.Bold = true;
        var row = 5;
        foreach (var entry in Rows(report))
        {
            for (var i = 0; i < entry.Values.Length; i++)
                if (i == 5 && entry.Quantity.HasValue) sheet.Cell(row, i + 1).Value = entry.Quantity.Value;
                else sheet.Cell(row, i + 1).Value = ProgressSnapshotExportService.SafeText(entry.Values[i]);
            row++;
        }
        sheet.SheetView.FreezeRows(4);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(HandoverReportViewModel report, DateTime start, DateTime end, Stream stream)
    {
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text("Báo cáo bàn giao - " + report.ProjectCode).FontSize(14).SemiBold();
                column.Item().Text(Period(start, end));
                column.Item().Text($"Truy xuất lúc UTC {report.RetrievedAtUtc:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
            });
            page.Content().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1); columns.RelativeColumn(2); columns.RelativeColumn(3);
                    columns.RelativeColumn(2); columns.RelativeColumn(1); columns.RelativeColumn(1);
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
        })).GeneratePdf(stream);
    }
}
