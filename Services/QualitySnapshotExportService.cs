using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using ConstructionProjectManagement.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class QualitySnapshotExportService
{
    private const long MaxBytes = 20L * 1024 * 1024;
    private static readonly string[] Headers = ["Dự án", "Loại", "Công việc", "Nội dung", "Ngày (UTC+07)", "Trạng thái"];

    public (byte[]? Data, string? Error) Export(QualitySnapshotRead snapshot, string format)
    {
        return ExportReports(snapshot.Projects.Select(project => project.Report).ToArray(),
            snapshot.StartUtc.AddHours(7), snapshot.EndUtc.AddHours(7).AddDays(-1), snapshot.GeneratedAt, true, format);
    }

    public (byte[]? Data, string? Error) ExportLive(QualityReportViewModel report, DateTime start, DateTime end, string format)
    {
        return ExportReports([report], start.Date, end.Date, report.RetrievedAtUtc, false, format);
    }

    private static (byte[]? Data, string? Error) ExportReports(IReadOnlyList<QualityReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, string format)
    {
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        // Live exports also count the placeholder row for an inaccessible latest inspection.
        var count = reports.Sum(report => (long)report.Incidents.Count + report.Rfis.Count +
            report.Inspections.Sum(group => (long)group.History.Count + (snapshot && group.Latest is null ? 0 : 1)));
        var limit = format == "xlsx" ? 50000 : 5000;
        if (count > limit) return (null, $"Báo cáo có {count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(reports, start, end, generatedAt, snapshot, stream);
        else WritePdf(reports, start, end, generatedAt, snapshot, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static string Period(DateTime start, DateTime end) =>
        $"Kỳ UTC+07: {start:dd/MM/yyyy} – {end:dd/MM/yyyy}";

    private static IEnumerable<string[]> Rows(IReadOnlyList<QualityReportViewModel> reports, bool snapshot)
    {
        foreach (var report in reports)
        {
            var code = report.ProjectCode;
            foreach (var incident in report.Incidents)
                yield return [code, "Sự cố", "", incident.Title, Date(incident.OccurredAtUtc), incident.Status.DisplayName()];
            foreach (var rfi in report.Rfis)
                yield return [code, "RFI", "", rfi.Subject, Date(rfi.CreatedAtUtc), rfi.Status.DisplayName()];
            foreach (var group in report.Inspections)
            {
                if (group.Latest is not null && (snapshot || group.LatestVisible))
                    yield return [code, "Kiểm tra mới nhất", group.TaskTitle, "", Date(group.Latest.RequestedAtUtc), group.Latest.Result.DisplayName()];
                else
                    yield return [code, "Kiểm tra mới nhất", group.TaskTitle, "", "", "Không thể hiển thị theo quyền"];
                foreach (var inspection in group.History)
                    yield return [code, "Lịch sử kiểm tra", group.TaskTitle, "", Date(inspection.RequestedAtUtc), inspection.Result.DisplayName()];
            }
        }
    }

    private static string Date(DateTime value) => value.AddHours(7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static void WriteXlsx(IReadOnlyList<QualityReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chat luong");
        sheet.Cell(1, 1).Value = snapshot ? "Báo cáo chất lượng đã chốt" : "Báo cáo chất lượng hiện hành";
        sheet.Cell(2, 1).Value = Period(start, end);
        sheet.Cell(3, 1).Value = $"{(snapshot ? "Chốt" : "Truy xuất")} lúc UTC: {generatedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        for (var i = 0; i < Headers.Length; i++) sheet.Cell(4, i + 1).Value = Headers[i];
        sheet.Row(4).Style.Font.Bold = true;
        var row = 5;
        foreach (var values in Rows(reports, snapshot))
        {
            for (var i = 0; i < values.Length; i++) sheet.Cell(row, i + 1).Value = ProgressSnapshotExportService.SafeText(values[i]);
            row++;
        }
        sheet.SheetView.FreezeRows(4);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(IReadOnlyList<QualityReportViewModel> reports,
        DateTime start, DateTime end, DateTime generatedAt, bool snapshot, Stream stream)
    {
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text(snapshot ? "Báo cáo chất lượng đã chốt" : "Báo cáo chất lượng hiện hành").FontSize(14).SemiBold();
                column.Item().Text(Period(start, end));
                column.Item().Text($"{(snapshot ? "Chốt" : "Truy xuất")} lúc UTC {generatedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
            });
            page.Content().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(2);
                    columns.RelativeColumn(3); columns.RelativeColumn(1); columns.RelativeColumn(1);
                });
                table.Header(header =>
                {
                    foreach (var title in Headers) header.Cell().BorderBottom(1).Padding(2).Text(title).SemiBold();
                });
                foreach (var values in Rows(reports, snapshot))
                    foreach (var value in values) table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
            });
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Trang "); text.CurrentPageNumber(); text.Span(" / "); text.TotalPages();
            });
        })).GeneratePdf(stream);
    }

}
