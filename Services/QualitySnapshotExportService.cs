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
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var count = snapshot.Projects.Sum(project => (long)project.Report.Incidents.Count + project.Report.Rfis.Count +
            project.Report.Inspections.Sum(group => (long)group.History.Count + (group.Latest is null ? 0 : 1)));
        var limit = format == "xlsx" ? 50000 : 5000;
        if (count > limit) return (null, $"Báo cáo có {count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(snapshot, stream);
        else WritePdf(snapshot, stream);
        if (stream.Length > MaxBytes) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private static string Period(QualitySnapshotRead snapshot) =>
        $"Kỳ UTC+07: {snapshot.StartUtc.AddHours(7):dd/MM/yyyy} – {snapshot.EndUtc.AddHours(7).AddDays(-1):dd/MM/yyyy}";

    private static IEnumerable<string[]> Rows(QualitySnapshotRead snapshot)
    {
        foreach (var project in snapshot.Projects)
        {
            var code = project.Report.ProjectCode;
            foreach (var incident in project.Report.Incidents)
                yield return [code, "Sự cố", "", incident.Title, Date(incident.OccurredAtUtc), incident.Status.DisplayName()];
            foreach (var rfi in project.Report.Rfis)
                yield return [code, "RFI", "", rfi.Subject, Date(rfi.CreatedAtUtc), rfi.Status.DisplayName()];
            foreach (var group in project.Report.Inspections)
            {
                if (group.Latest is not null)
                    yield return [code, "Kiểm tra mới nhất", group.TaskTitle, "", Date(group.Latest.RequestedAtUtc), group.Latest.Result.DisplayName()];
                else
                    yield return [code, "Kiểm tra mới nhất", group.TaskTitle, "", "", "Không thể hiển thị theo quyền"];
                foreach (var inspection in group.History)
                    yield return [code, "Lịch sử kiểm tra", group.TaskTitle, "", Date(inspection.RequestedAtUtc), inspection.Result.DisplayName()];
            }
        }
    }

    private static string Date(DateTime value) => value.AddHours(7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static void WriteXlsx(QualitySnapshotRead snapshot, Stream stream)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chat luong");
        sheet.Cell(1, 1).Value = "Báo cáo chất lượng đã chốt";
        sheet.Cell(2, 1).Value = Period(snapshot);
        sheet.Cell(3, 1).Value = $"Chốt lúc UTC: {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.";
        for (var i = 0; i < Headers.Length; i++) sheet.Cell(4, i + 1).Value = Headers[i];
        sheet.Row(4).Style.Font.Bold = true;
        var row = 5;
        foreach (var values in Rows(snapshot))
        {
            for (var i = 0; i < values.Length; i++) sheet.Cell(row, i + 1).Value = ProgressSnapshotExportService.SafeText(values[i]);
            row++;
        }
        sheet.SheetView.FreezeRows(4);
        workbook.SaveAs(stream);
    }

    private static void WritePdf(QualitySnapshotRead snapshot, Stream stream)
    {
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text("Báo cáo chất lượng đã chốt").FontSize(14).SemiBold();
                column.Item().Text(Period(snapshot));
                column.Item().Text($"Chốt lúc UTC {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; không tái dựng trạng thái cuối kỳ.");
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
                foreach (var values in Rows(snapshot))
                    foreach (var value in values) table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
            });
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Trang "); text.CurrentPageNumber(); text.Span(" / "); text.TotalPages();
            });
        })).GeneratePdf(stream);
    }

}
