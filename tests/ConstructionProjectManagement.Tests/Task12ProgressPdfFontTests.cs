using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using QuestPDF.Infrastructure;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

[CollectionDefinition("Task12 PDF font", DisableParallelization = true)]
public sealed class Task12PdfFontCollection;

[Collection("Task12 PDF font")]
public sealed class Task12ProgressPdfFontTests
{
    [Fact]
    public void PdfRendersVietnameseWithoutMissingGlyphs()
    {
        var oldSetting = QuestPDF.Settings.ThrowOnMissingTextGlyphs;
        try
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
            var title = "À Á Ả Ã Ạ Ă Ằ Ắ Ẳ Ẵ Ặ Â Ầ Ấ Ẩ Ẫ Ậ Đ È É Ẻ Ẽ Ẹ Ê Ề Ế Ể Ễ Ệ " +
                "Ì Í Ỉ Ĩ Ị Ò Ó Ỏ Õ Ọ Ô Ồ Ố Ổ Ỗ Ộ Ơ Ờ Ớ Ở Ỡ Ợ Ù Ú Ủ Ũ Ụ Ư Ừ Ứ Ử Ữ Ự Ỳ Ý Ỷ Ỹ Ỵ " +
                "à á ả ã ạ ă ằ ắ ẳ ẵ ặ â ầ ấ ẩ ẫ ậ đ è é ẻ ẽ ẹ ê ề ế ể ễ ệ " +
                "ì í ỉ ĩ ị ò ó ỏ õ ọ ô ồ ố ổ ỗ ộ ơ ờ ớ ở ỡ ợ ù ú ủ ũ ụ ư ừ ứ ử ữ ự ỳ ý ỷ ỹ ỵ";
            var task = new ProgressReportRow(1, title, "1", new DateTime(2026, 3, 1),
                new DateTime(2026, 3, 2), null, null, TaskStatus.InProgress, 10m, Guid.NewGuid());
            var report = new ProgressReportViewModel { ProjectCode = "Dự án", Tasks = [task] };
            var snapshot = new ProgressSnapshotRead(1, new DateTime(2026, 2, 28, 17, 0, 0),
                new DateTime(2026, 3, 3, 17, 0, 0), new DateTime(2026, 3, 4), "PM", null,
                Guid.NewGuid(), false, true, new ProgressSnapshotPayload([new ProgressSnapshotProject(1, report)]));
            var (data, error) = new ProgressSnapshotExportService().Export(snapshot, "pdf");
            Assert.Null(error);
            Assert.NotNull(data);
        }
        finally
        {
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = oldSetting;
        }
    }
}
