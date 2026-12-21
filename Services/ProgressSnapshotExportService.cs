using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using ConstructionProjectManagement.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class ProgressSnapshotExportService
{
    private const int XlsxMaxRows = 50000;
    private const int PdfMaxRows = 5000;
    private const long MaxBytes = 20L * 1024 * 1024;

    public (byte[]? Data, string? Error) Export(ProgressSnapshotRead snapshot, string format)
    {
        return ExportReports(snapshot.Payload.Projects.Select(project => project.Report).ToArray(),
            snapshot.StartUtc.AddHours(7), snapshot.EndUtc.AddHours(7).AddDays(-1), snapshot.GeneratedAt, true, format);
    }

    public (byte[]? Data, string? Error) ExportLive(ProgressReportViewModel report, DateTime start, DateTime end, string format)
    {
        return ExportReports([report], start.Date, end.Date, report.RetrievedAtUtc, false, format);
    }

    private static (byte[]? Data, string? Error) ExportReports(IReadOnlyList<ProgressReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, string format)
    {
        var rows = reports.Sum(report => (long)report.Tasks.Count);
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var limit = format == "xlsx" ? XlsxMaxRows : PdfMaxRows;
        if (rows > limit) return (null, $"Báo cáo có {rows} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(reports, start, end, generatedAt, snapshot, stream);
        else WritePdf(reports, start, end, generatedAt, snapshot, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static void WriteXlsx(IReadOnlyList<ProgressReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Tien do");
        sheet.Cell(1, 1).Value = snapshot ? "Báo cáo tiến độ đã chốt" : "Báo cáo tiến độ hiện hành";
        sheet.Cell(2, 1).Value = $"Kỳ UTC+07: {start:dd/MM/yyyy} – {end:dd/MM/yyyy}";
        sheet.Cell(3, 1).Value = $"{(snapshot ? "Chốt" : "Truy xuất")} lúc UTC: {generatedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        sheet.Cell(4, 1).Value = "Ngày thực tế là giá trị lưu; nguồn gốc múi giờ không xác định.";
        var headers = new[] { "Dự án", "WBS", "Công việc", "Bắt đầu kế hoạch", "Kết thúc kế hoạch",
            "Bắt đầu thực tế", "Kết thúc thực tế", "Trạng thái hiện tại", "Hoàn thành (%)" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(5, index + 1).Value = headers[index];
        sheet.Row(5).Style.Font.Bold = true;
        var row = 6;
        foreach (var report in reports)
        foreach (var task in report.Tasks)
        {
            var values = Values(report, task);
            for (var column = 0; column < values.Length; column++) sheet.Cell(row, column + 1).Value = SafeText(values[column]);
            row++;
        }
        sheet.SheetView.FreezeRows(5);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(IReadOnlyList<ProgressReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, Stream stream)
    {
        var document = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
                page.Header().Column(column =>
                {
                    column.Item().Text(snapshot ? "Báo cáo tiến độ đã chốt" : "Báo cáo tiến độ hiện hành").FontSize(14).SemiBold();
                    column.Item().Text($"Kỳ UTC+07: {start:dd/MM/yyyy} – {end:dd/MM/yyyy}");
                    column.Item().Text($"{(snapshot ? "Chốt" : "Truy xuất")} lúc UTC {generatedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
                    column.Item().Text("Ngày thực tế là giá trị lưu; nguồn gốc múi giờ không xác định.");
                });
                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(2);
                        columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1);
                        columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1);
                    });
                    table.Header(header =>
                    {
                        foreach (var title in new[] { "Dự án", "WBS", "Công việc", "Bắt đầu KH", "Kết thúc KH",
                                     "Bắt đầu TT", "Kết thúc TT", "Trạng thái", "Hoàn thành (%)" })
                            header.Cell().BorderBottom(1).Padding(2).Text(title).SemiBold();
                    });
                    foreach (var report in reports)
                    foreach (var task in report.Tasks)
                        foreach (var value in Values(report, task))
                            table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
                });
                page.Footer().AlignRight().Text(text =>
                {
                    text.Span("Trang ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        });
        document.GeneratePdf(stream);
    }

    private static string[] Values(ProgressReportViewModel report, ProgressReportRow task) =>
    [
        report.ProjectCode, task.WbsCode ?? "", task.Title,
        task.PlannedStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        task.PlannedEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        task.ActualStart?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "",
        task.ActualEnd?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "",
        task.Status.DisplayName(), task.PercentComplete.ToString(CultureInfo.InvariantCulture)
    ];

    internal static string SafeText(string value)
    {
        var trimmed = value.TrimStart();
        return value.Length > 0 && (value[0] is '\t' or '\r' or '\n' ||
            trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@') ? "'" + value : value;
    }
}
