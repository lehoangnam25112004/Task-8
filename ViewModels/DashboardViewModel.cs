using System.Text.Json.Serialization;

namespace ConstructionProjectManagement.ViewModels;

public sealed record DashboardCurrencyTotal(string CurrencyCode, decimal RecordedExpense);

public sealed class DashboardViewModel
{
    public int ActiveUserCount { get; init; }
    public int ProjectCount { get; init; }
    public int ActiveProjectCount { get; init; }
    public int CompletedProjectCount { get; init; }
    public int OpenTaskCount { get; init; }
    public int OverdueTaskCount { get; init; }
    public int PendingMaterialRequestCount { get; init; }
    public int PendingInspectionCount { get; init; }
    public int OpenIncidentCount { get; init; }
    public int OpenRfiCount { get; init; }
    public int OverdueQualityCount { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyCollection<DashboardCurrencyTotal>? RecordedExpenseByCurrency { get; init; }
}
