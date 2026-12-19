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
        var rows = snapshot.Payload.Projects.Sum(project => (long)project.Report.Tasks.Count);
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var limit = format == "xlsx" ? XlsxMaxRows : PdfMaxRows;
        if (rows > limit) return (null, $"Báo cáo có {rows} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(snapshot, stream);
        else WritePdf(snapshot, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static void WriteXlsx(ProgressSnapshotRead snapshot, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Tien do");
        sheet.Cell(1, 1).Value = "Báo cáo tiến độ đã chốt";
        sheet.Cell(2, 1).Value = $"Kỳ UTC+07: {snapshot.StartUtc.AddHours(7):dd/MM/yyyy} – {snapshot.EndUtc.AddHours(7).AddDays(-1):dd/MM/yyyy}";
        sheet.Cell(3, 1).Value = $"Chốt lúc UTC: {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        sheet.Cell(4, 1).Value = "Ngày thực tế là giá trị lưu; nguồn gốc múi giờ không xác định.";
        var headers = new[] { "Dự án", "WBS", "Công việc", "Bắt đầu kế hoạch", "Kết thúc kế hoạch",
            "Bắt đầu thực tế", "Kết thúc thực tế", "Trạng thái hiện tại", "Hoàn thành (%)" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(5, index + 1).Value = headers[index];
        sheet.Row(5).Style.Font.Bold = true;
        var row = 6;
        foreach (var project in snapshot.Payload.Projects)
        foreach (var task in project.Report.Tasks)
        {
            var values = Values(project, task);
            for (var column = 0; column < values.Length; column++) sheet.Cell(row, column + 1).Value = SafeText(values[column]);
            row++;
        }
        sheet.SheetView.FreezeRows(5);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(ProgressSnapshotRead snapshot, Stream stream)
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
                    column.Item().Text("Báo cáo tiến độ đã chốt").FontSize(14).SemiBold();
                    column.Item().Text($"Kỳ UTC+07: {snapshot.StartUtc.AddHours(7):dd/MM/yyyy} – {snapshot.EndUtc.AddHours(7).AddDays(-1):dd/MM/yyyy}");
                    column.Item().Text($"Chốt lúc UTC {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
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
                    foreach (var project in snapshot.Payload.Projects)
                    foreach (var task in project.Report.Tasks)
                        foreach (var value in Values(project, task))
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

    private static string[] Values(ProgressSnapshotProject project, ProgressReportRow task) =>
    [
        project.Report.ProjectCode, task.WbsCode ?? "", task.Title,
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
