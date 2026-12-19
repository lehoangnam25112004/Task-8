using System.Globalization;
using ClosedXML.Excel;
using ConstructionProjectManagement.ViewModels;
using ConstructionProjectManagement.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ConstructionProjectManagement.Services;

public sealed class CostSnapshotExportService
{
    private static readonly string[] InternalHeaders = ["Bảng", "Nội dung", "Ngày", "Ghi nhận", "Xác nhận",
        "Dự toán", "Chênh lệch", "Ghi nhận trực tiếp", "Xác nhận trực tiếp"];
    private static readonly string[] ClientHeaders = ["Đơn vị tiền", "Xác nhận lũy kế", "Dự toán", "Chênh lệch"];

    public (byte[]? Data, string? Error) Export(CostSnapshotRead snapshot, string format)
    {
        if (format is not ("xlsx" or "pdf")) return (null, "Định dạng xuất không hợp lệ.");
        var rows = snapshot.Projects.Select(x => Rows(x).ToArray()).ToArray();
        var count = rows.Sum(x => (long)x.Length);
        var limit = format == "xlsx" ? 50000 : 5000;
        if (count > limit) return (null, $"Báo cáo có {count} dòng dữ liệu, vượt giới hạn {limit} dòng của {format.ToUpperInvariant()}.");
        if (format == "xlsx" && rows.SelectMany(x => x).SelectMany(x => x.Numbers)
            .Any(x => x.HasValue && !Task12ExcelPrecision.CanRepresent(x.Value)))
            return (null, Task12ExcelPrecision.Error);
        using var stream = new MemoryStream();
        if (format == "xlsx") WriteXlsx(snapshot, rows, stream);
        else WritePdf(snapshot, rows, stream);
        if (stream.Length > 20L * 1024 * 1024) return (null, "Tệp báo cáo vượt giới hạn 20 MiB; không thể xuất.");
        return (stream.ToArray(), null);
    }

    private sealed record Row(string Table, string Name, string Date, decimal?[] Numbers);

    private static IEnumerable<Row> Rows(CostSnapshotProjectRead project)
    {
        if (project.Client is { } client)
        {
            yield return new("Tổng công bố", client.CurrencyCode, "",
                [null, client.ConfirmedToCutoff, client.Baseline, client.Variance, null, null]);
        }
        else if (project.Internal is { } report)
        {
            yield return new("Tổng", report.CurrencyCode, "",
                [report.RecordedInPeriod, report.ConfirmedToCutoff, report.Baseline, report.Variance, null, null]);
            yield return new("Tổng", "Xác nhận trong kỳ", "",
                [null, report.ConfirmedInPeriod, null, null, null, null]);
            yield return new("Chưa phân bổ WBS", "", "",
                [report.UnallocatedRecorded, report.UnallocatedConfirmed, null, null, null, null]);
            foreach (var category in report.Categories)
                yield return new("Danh mục", category.Category, "", [category.Recorded, category.Confirmed, null, null, null, null]);
            foreach (var item in report.WorkItems)
                yield return new("WBS", $"{item.Code} {item.Name}", "",
                    [item.SubtreeRecorded, item.SubtreeConfirmed, report.Baseline.HasValue ? item.SubtreeBudget : null, null, item.DirectRecorded, item.DirectConfirmed]);
            foreach (var expense in report.Expenses)
                yield return new("Chi phí", $"{expense.Category}: {expense.Description} ({expense.Status?.DisplayName() ?? "Dữ liệu cũ"})",
                    expense.ExpenseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    [expense.Amount, expense.Status == Models.ExpenseStatus.Confirmed ? expense.Amount : null, null, null, null, null]);
            foreach (var maintenance in report.Maintenance)
                yield return new("Bảo trì tham chiếu", $"{maintenance.EquipmentCode} {maintenance.EquipmentName}: {ConstructionProjectManagement.Helpers.UiDisplay.Category(maintenance.MaintenanceType)}",
                    maintenance.PerformedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    [maintenance.Cost, null, null, null, null, null]);
        }
    }

    private static string Period(CostSnapshotRead snapshot) =>
        $"Kỳ UTC+07: {snapshot.StartUtc.AddHours(7):dd/MM/yyyy} – {snapshot.EndUtc.AddHours(7).AddDays(-1):dd/MM/yyyy}";

    private static string[] Headers(CostSnapshotProjectRead project) =>
        project.Client is not null ? ClientHeaders : project.Internal is not null ? InternalHeaders : ["Nội dung"];

    private static void WriteXlsx(CostSnapshotRead snapshot, IReadOnlyList<Row[]> rows, Stream stream)
    {
        using var workbook = new XLWorkbook();
        for (var index = 0; index < snapshot.Projects.Count; index++)
        {
            var sheet = workbook.Worksheets.Add(index == 0 ? "Chi phi" : $"Du an {index + 1}");
            sheet.Cell(1, 1).Value = ProgressSnapshotExportService.SafeText("Báo cáo chi phí đã chốt - " + snapshot.Projects[index].ProjectCode);
            sheet.Cell(2, 1).Value = Period(snapshot);
            sheet.Cell(3, 1).Value = $"Chốt lúc UTC {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; trạng thái lúc truy xuất, không tái dựng cuối kỳ.";
            if (snapshot.Projects[index].Internal is not null)
                sheet.Cell(4, 1).Value = "Bảo trì chỉ tham chiếu, không cộng vào chi phí và chênh lệch.";
            var client = snapshot.Projects[index].Client is not null;
            var headers = Headers(snapshot.Projects[index]);
            for (var column = 0; column < headers.Length; column++) sheet.Cell(5, column + 1).Value = headers[column];
            sheet.Row(5).Style.Font.Bold = true;
            var rowNumber = 6;
            foreach (var row in rows[index])
            {
                if (client)
                {
                    sheet.Cell(rowNumber, 1).Value = ProgressSnapshotExportService.SafeText(row.Name);
                    for (var column = 0; column < 3; column++)
                        if (row.Numbers[column + 1].HasValue) sheet.Cell(rowNumber, column + 2).Value = row.Numbers[column + 1]!.Value;
                }
                else
                {
                    sheet.Cell(rowNumber, 1).Value = ProgressSnapshotExportService.SafeText(row.Table);
                    sheet.Cell(rowNumber, 2).Value = ProgressSnapshotExportService.SafeText(row.Name);
                    sheet.Cell(rowNumber, 3).Value = ProgressSnapshotExportService.SafeText(row.Date);
                    for (var column = 0; column < row.Numbers.Length; column++)
                        if (row.Numbers[column].HasValue) sheet.Cell(rowNumber, column + 4).Value = row.Numbers[column]!.Value;
                }
                rowNumber++;
            }
            sheet.SheetView.FreezeRows(5);
        }
        workbook.SaveAs(stream);
    }

    private static void WritePdf(CostSnapshotRead snapshot, IReadOnlyList<Row[]> rows, Stream stream)
    {
        Document.Create(document =>
        {
            for (var index = 0; index < snapshot.Projects.Count; index++)
            {
                var project = snapshot.Projects[index];
                var projectRows = rows[index];
                var headers = Headers(project);
                document.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(24);
                    page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8));
                    page.Header().Column(column =>
                    {
                        column.Item().Text("Báo cáo chi phí đã chốt - " + project.ProjectCode).FontSize(14).SemiBold();
                        column.Item().Text(Period(snapshot));
                        column.Item().Text($"Chốt lúc UTC {snapshot.GeneratedAt:yyyy-MM-dd HH:mm:ss}; trạng thái lúc truy xuất, không tái dựng cuối kỳ.");
                        if (project.Internal is not null)
                            column.Item().Text("Bảo trì chỉ tham chiếu, không cộng vào chi phí và chênh lệch.");
                    });
                    page.Content().PaddingTop(8).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            for (var i = 0; i < headers.Length; i++) columns.RelativeColumn(i == 1 && project.Internal is not null ? 2 : 1);
                        });
                        table.Header(header =>
                        {
                            foreach (var text in headers) header.Cell().BorderBottom(1).Padding(2).Text(text).SemiBold();
                        });
                        foreach (var row in projectRows)
                        {
                            var values = project.Client is not null
                                ? new[] { row.Name }.Concat(row.Numbers.Skip(1).Take(3).Select(x => x?.ToString(CultureInfo.InvariantCulture) ?? ""))
                                : new[] { row.Table, row.Name, row.Date }.Concat(row.Numbers.Select(x => x?.ToString(CultureInfo.InvariantCulture) ?? ""));
                            foreach (var value in values)
                                table.Cell().BorderBottom(0.25f).Padding(2).Text(value);
                        }
                    });
                    page.Footer().AlignRight().Text(text =>
                    {
                        text.Span("Trang "); text.CurrentPageNumber(); text.Span(" / "); text.TotalPages();
                    });
                });
            }
        }).GeneratePdf(stream);
    }
}
