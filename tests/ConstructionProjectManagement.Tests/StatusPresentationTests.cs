using ConstructionProjectManagement.Models;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

public sealed class StatusPresentationTests
{
    [Theory]
    [InlineData(typeof(ProjectStatus))]
    [InlineData(typeof(ContractStatus))]
    [InlineData(typeof(DocumentApprovalStatus))]
    [InlineData(typeof(AmendmentApprovalStatus))]
    [InlineData(typeof(ProjectPhaseStatus))]
    [InlineData(typeof(WbsItemStatus))]
    [InlineData(typeof(TaskStatus))]
    [InlineData(typeof(ConstructionLogStatus))]
    [InlineData(typeof(MaterialRequestStatus))]
    [InlineData(typeof(EquipmentStatus))]
    [InlineData(typeof(EquipmentCondition))]
    [InlineData(typeof(IncidentStatus))]
    [InlineData(typeof(RfiStatus))]
    [InlineData(typeof(InspectionResult))]
    [InlineData(typeof(PunchListStatus))]
    [InlineData(typeof(ExpenseStatus))]
    [InlineData(typeof(BudgetVersionStatus))]
    [InlineData(typeof(HandoverStatus))]
    [InlineData(typeof(ChecklistCheckStatus))]
    public void StatusEnumsHaveVietnameseLabels(Type enumType)
    {
        foreach (Enum value in Enum.GetValues(enumType))
            Assert.NotEqual(value.ToString(), value.DisplayName());
    }

    [Fact]
    public void BadgeColorsReflectStatusMeaning()
    {
        Assert.Equal("text-bg-primary", ProjectStatus.InProgress.StatusBadgeClass());
        Assert.Equal("text-bg-success", ContractStatus.Completed.StatusBadgeClass());
        Assert.Equal("text-bg-warning", DocumentApprovalStatus.PendingReview.StatusBadgeClass());
        Assert.Equal("text-bg-danger", InspectionResult.Failed.StatusBadgeClass());
        Assert.Equal("text-bg-secondary", WbsItemStatus.Archived.StatusBadgeClass());
        Assert.Equal("Tạm dừng", "Paused".ExecutionStatusName());
        Assert.Equal("text-bg-warning", "Paused".ExecutionStatusBadgeClass());
    }
}
