using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.ViewModels;

public sealed class ProgressSnapshotCreate
{
    public List<int> ProjectIds { get; set; } = [];
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
}

public sealed record ProgressSnapshotProject(int ProjectId, ProgressReportViewModel Report);
public sealed record ProgressSnapshotPayload(IReadOnlyList<ProgressSnapshotProject> Projects);
public sealed record ProgressSnapshotRead(int Id, DateTime StartUtc, DateTime EndUtc, DateTime GeneratedAt,
    string GeneratedBy, DateTime? PublishedAt, Guid RowVersion, bool CanPublish, bool CanExport, ProgressSnapshotPayload Payload);
