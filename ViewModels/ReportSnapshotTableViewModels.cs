namespace ConstructionProjectManagement.ViewModels;

public sealed record SnapshotProjectRow<T>(int ProjectId, string ProjectCode, string? ProjectName, T Data);

public sealed record SnapshotSummaryProject(string Code, string? Name, DateTime RetrievedAtUtc);

public sealed record SnapshotSummaryViewModel(DateTime StartUtc, DateTime EndUtc, DateTime GeneratedAt,
    string GeneratedBy, DateTime? PublishedAt, IReadOnlyList<SnapshotSummaryProject> Projects);

public sealed record QualitySnapshotInspectionRow(QualityInspectionGroup Group, QualityInspectionRow? History);
