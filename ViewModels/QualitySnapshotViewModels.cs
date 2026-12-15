namespace ConstructionProjectManagement.ViewModels;

public sealed record QualitySnapshotProject(int ProjectId, QualityReportViewModel Internal,
    QualityReportViewModel Client);
public sealed record QualitySnapshotPayload(IReadOnlyList<QualitySnapshotProject> Projects);
public sealed record QualitySnapshotProjectRead(int ProjectId, QualityReportViewModel Report);
public sealed record QualitySnapshotRead(int Id, DateTime StartUtc, DateTime EndUtc, DateTime GeneratedAt,
    string GeneratedBy, DateTime? PublishedAt, Guid RowVersion, bool CanPublish,
    IReadOnlyList<QualitySnapshotProjectRead> Projects, bool CanExport = false);
public sealed record QualitySnapshotTables(PagedTableViewModel<QualityIncidentRow> Incidents,
    PagedTableViewModel<QualityRfiRow> Rfis, IReadOnlyDictionary<int, PagedTableViewModel<QualityInspectionRow>> Histories);
