namespace ConstructionProjectManagement.ViewModels;

public sealed record CostSnapshotExpenseSource(int Id, int? TaskId, int? WorkItemId, int? TaskWorkItemId, Guid RowVersion);
public sealed record CostSnapshotSources(int? BudgetId, Guid? BudgetVersion,
    IReadOnlyList<CostSnapshotExpenseSource> InternalExpenses,
    IReadOnlyList<CostSnapshotExpenseSource> ConfirmedExpenses,
    IReadOnlyList<int> WorkItemIds, IReadOnlyList<int> MaintenanceIds);
public sealed record CostSnapshotClientReport(string ProjectCode, string CurrencyCode,
    DateTime RetrievedAtUtc, decimal ConfirmedToCutoff, decimal? Baseline, decimal? Variance);
public sealed record CostSnapshotProject(int ProjectId, CostReportViewModel Internal,
    CostSnapshotClientReport Client, CostSnapshotSources Sources);
public sealed record CostSnapshotPayload(IReadOnlyList<CostSnapshotProject> Projects);
public sealed record CostSnapshotProjectRead(int ProjectId, string ProjectCode,
    CostReportViewModel? Internal, CostSnapshotClientReport? Client);
public sealed record CostSnapshotRead(int Id, DateTime StartUtc, DateTime EndUtc, DateTime GeneratedAt,
    string GeneratedBy, DateTime? PublishedAt, Guid RowVersion, bool CanPublish, bool CanExport,
    IReadOnlyList<CostSnapshotProjectRead> Projects);
public sealed record CostSnapshotListRow(CostReportProject Project, CostSnapshotRead? Snapshot, CostSnapshotProjectRead? Report);
public sealed record CostSnapshotTables(PagedTableViewModel<CostReportCategory> Categories,
    PagedTableViewModel<CostReportWorkItem> WorkItems, PagedTableViewModel<CostReportRow> Expenses,
    PagedTableViewModel<CostReportMaintenance> Maintenance);
