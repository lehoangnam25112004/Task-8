namespace ConstructionProjectManagement.ViewModels;

public sealed record ResourceSnapshotProject(int ProjectId, ResourceReportViewModel Internal, ResourceReportViewModel Client);
public sealed record ResourceSnapshotPayload(IReadOnlyList<ResourceSnapshotProject> Projects);
public sealed record ResourceSnapshotProjectRead(int ProjectId, ResourceReportViewModel Report);
public sealed record ResourceSnapshotRead(int Id, DateTime StartUtc, DateTime EndUtc, DateTime GeneratedAt,
    string GeneratedBy, DateTime? PublishedAt, Guid RowVersion, bool CanPublish, bool CanExport,
    IReadOnlyList<ResourceSnapshotProjectRead> Projects);
public sealed record ResourceSnapshotTables(PagedTableViewModel<ResourceQuantityTotal> Totals,
    PagedTableViewModel<ResourceQuantityRow> Rows, PagedTableViewModel<ResourceEquipmentAssignmentRow> Equipment);
