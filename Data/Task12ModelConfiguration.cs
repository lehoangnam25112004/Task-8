using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Data;

internal static class Task12ModelConfiguration
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<Task12AuditLog>().ToTable("Task12AuditLogs");
        builder.Entity<Task12AuditLog>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId);
        builder.Entity<Task12AuditLog>().HasOne(x => x.BudgetVersion).WithMany().HasForeignKey(x => x.BudgetVersionId);
        builder.Entity<Project>().Property(x => x.CurrencyCode).HasDefaultValue("VND");
        builder.Entity<ProjectExpense>().Property(x => x.CurrencyCode).HasDefaultValue("VND");
        builder.Entity<ProjectExpense>().HasIndex(x => new { x.ProjectId, x.ExpenseCode })
            .IsUnique().HasFilter("\"ExpenseCode\" IS NOT NULL");
        builder.Entity<ProjectExpense>().HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId);
        builder.Entity<ProjectExpense>().HasOne(x => x.Task).WithMany().HasForeignKey(x => x.TaskId);
        builder.Entity<ProjectExpense>().HasOne(x => x.CorrectionOfExpense).WithMany().HasForeignKey(x => x.CorrectionOfExpenseId);
        builder.Entity<ProjectExpense>().HasOne(x => x.ConfirmedBy).WithMany().HasForeignKey(x => x.ConfirmedById);
        builder.Entity<ProjectExpense>().ToTable("ProjectExpenses", table =>
        {
            table.HasCheckConstraint("CK_Task12_ExpenseAmount", "\"Status\" IS NULL OR cpms_valid_task12_amount(\"Amount\", 0)");
            table.HasCheckConstraint("CK_Task12_ExpenseStatus", "\"Status\" IS NULL OR \"Status\" BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_Task12_ExpenseCategory", "\"CategoryType\" IS NULL OR \"CategoryType\" BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_Task12_ExpenseDiscipline", "\"Discipline\" IS NULL OR \"Discipline\" BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_Task12_Correction",
                "(\"CorrectionOfExpenseId\" IS NULL AND \"CorrectionDirection\" IS NULL) OR " +
                "(\"CorrectionOfExpenseId\" IS NOT NULL AND \"CorrectionOfExpenseId\" <> \"Id\" AND \"CorrectionDirection\" IN (0, 1))");
        });
        builder.Entity<ProjectHandover>().HasIndex(x => new { x.ProjectId, x.HandoverCode })
            .IsUnique().HasFilter("\"HandoverCode\" IS NOT NULL");
        builder.Entity<ProjectHandover>().HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId);
        builder.Entity<ProjectHandover>().HasOne(x => x.AssignedReceiver).WithMany().HasForeignKey(x => x.AssignedReceiverId);
        builder.Entity<ProjectHandover>().HasOne(x => x.AcceptedBy).WithMany().HasForeignKey(x => x.AcceptedById);
        builder.Entity<ProjectHandover>().HasOne(x => x.ChecklistTemplateVersion).WithMany().HasForeignKey(x => x.ChecklistTemplateVersionId);
        builder.Entity<ProjectHandover>().HasOne(x => x.SupplementOfHandover).WithMany().HasForeignKey(x => x.SupplementOfHandoverId);
        builder.Entity<ProjectHandover>().ToTable("ProjectHandovers", table =>
        {
            table.HasCheckConstraint("CK_Task12_HandoverStatus", "\"Status\" IS NULL OR \"Status\" BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_Task12_HandoverType", "\"HandoverType\" IN (0, 1)");
            table.HasCheckConstraint("CK_Task12_HandoverConfirmation",
                "\"Status\" IS NULL OR (\"Status\" = 2 AND \"IsConfirmed\" = 1) OR (\"Status\" <> 2 AND \"IsConfirmed\" = 0)");
        });
        builder.Entity<ProjectBudgetVersion>().HasIndex(x => new { x.ProjectId, x.VersionNo }).IsUnique();
        builder.Entity<ProjectBudgetVersion>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId);
        builder.Entity<ProjectBudgetVersion>().HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById);
        builder.Entity<ProjectBudgetVersion>().HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById);
        builder.Entity<ProjectBudgetVersion>().Property(x => x.TotalBudgetAmount).HasPrecision(18, 2);
        builder.Entity<ProjectBudgetVersion>().ToTable("ProjectBudgetVersions", table =>
        {
            table.HasCheckConstraint("CK_Task12_BudgetAmount", "cpms_valid_task12_amount(\"TotalBudgetAmount\", 1)");
            table.HasCheckConstraint("CK_Task12_BudgetStatus", "\"Status\" BETWEEN 0 AND 2 AND \"VersionNo\" > 0");
        });
        builder.Entity<ProjectBudgetAllocation>().HasOne(x => x.BudgetVersion).WithMany(x => x.Allocations).HasForeignKey(x => x.BudgetVersionId);
        builder.Entity<ProjectBudgetAllocation>().HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId);
        builder.Entity<ProjectBudgetAllocation>().HasIndex(x => new { x.BudgetVersionId, x.WorkItemId, x.CategoryType }).IsUnique();
        builder.Entity<ProjectBudgetAllocation>().Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        builder.Entity<ProjectBudgetAllocation>().ToTable("ProjectBudgetAllocations", table =>
            table.HasCheckConstraint("CK_Task12_Allocation", "cpms_valid_task12_amount(\"AllocatedAmount\", 1) AND \"CategoryType\" BETWEEN 0 AND 6"));
        builder.Entity<ExpenseDocumentLink>().HasOne(x => x.ProjectExpense).WithMany(x => x.Documents).HasForeignKey(x => x.ProjectExpenseId);
        builder.Entity<ExpenseDocumentLink>().HasOne(x => x.ProjectDocument).WithMany().HasForeignKey(x => x.ProjectDocumentId);
        builder.Entity<ExpenseDocumentLink>().HasOne(x => x.DocumentVersion).WithMany().HasForeignKey(x => x.DocumentVersionId);
        builder.Entity<ExpenseDocumentLink>().HasIndex(x => new { x.ProjectExpenseId, x.DocumentVersionId }).IsUnique();
        builder.Entity<ExpenseHistory>().HasOne(x => x.ProjectExpense).WithMany(x => x.History).HasForeignKey(x => x.ProjectExpenseId);
        builder.Entity<ExpenseHistory>().Property(x => x.AmountSnapshot).HasPrecision(18, 2);
        builder.Entity<ChecklistTemplateVersion>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId);
        builder.Entity<ChecklistTemplateVersion>().HasIndex(x => new { x.ProjectId, x.HandoverType, x.VersionNo }).IsUnique();
        builder.Entity<HandoverItem>().HasOne(x => x.ProjectHandover).WithMany(x => x.Items).HasForeignKey(x => x.ProjectHandoverId);
        builder.Entity<HandoverItem>().HasOne(x => x.WorkItem).WithMany().HasForeignKey(x => x.WorkItemId);
        builder.Entity<HandoverItem>().HasOne(x => x.Task).WithMany().HasForeignKey(x => x.TaskId);
        builder.Entity<HandoverItem>().Property(x => x.DeliveredQuantity).HasPrecision(18, 2);
        builder.Entity<HandoverItem>().ToTable("HandoverItems", table =>
        {
            table.HasCheckConstraint("CK_Task12_HandoverItem", "\"WorkItemId\" IS NOT NULL OR \"TaskId\" IS NOT NULL OR length(trim(\"ItemDescription\")) > 0");
            table.HasCheckConstraint("CK_Task12_DeliveredQuantity", "\"DeliveredQuantity\" IS NULL OR cpms_valid_task12_amount(\"DeliveredQuantity\", 1)");
        });
        builder.Entity<HandoverChecklistItem>().HasOne(x => x.ProjectHandover).WithMany(x => x.Checklist).HasForeignKey(x => x.ProjectHandoverId);
        builder.Entity<HandoverChecklistItem>().HasOne(x => x.CheckedBy).WithMany().HasForeignKey(x => x.CheckedById);
        builder.Entity<HandoverChecklistItem>().ToTable("HandoverChecklistItems", table =>
            table.HasCheckConstraint("CK_Task12_Checklist", "\"CheckStatus\" BETWEEN 0 AND 2 AND \"Domain\" BETWEEN 0 AND 3"));
        builder.Entity<HandoverDocumentLink>().HasOne(x => x.ProjectHandover).WithMany(x => x.Documents).HasForeignKey(x => x.ProjectHandoverId);
        builder.Entity<HandoverDocumentLink>().HasOne(x => x.ProjectDocument).WithMany().HasForeignKey(x => x.ProjectDocumentId);
        builder.Entity<HandoverDocumentLink>().HasOne(x => x.DocumentVersion).WithMany().HasForeignKey(x => x.DocumentVersionId);
        builder.Entity<HandoverDocumentLink>().HasIndex(x => new { x.ProjectHandoverId, x.DocumentVersionId, x.DocumentRole }).IsUnique();
        builder.Entity<HandoverInspectionLink>().HasOne(x => x.ProjectHandover).WithMany(x => x.Inspections).HasForeignKey(x => x.ProjectHandoverId);
        builder.Entity<HandoverInspectionLink>().HasOne(x => x.InspectionRequest).WithMany().HasForeignKey(x => x.InspectionRequestId);
        builder.Entity<HandoverInspectionLink>().HasIndex(x => new { x.ProjectHandoverId, x.InspectionRequestId }).IsUnique();
        builder.Entity<HandoverHistory>().HasOne(x => x.ProjectHandover).WithMany(x => x.History).HasForeignKey(x => x.ProjectHandoverId);
        builder.Entity<ReportSnapshot>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId);
        builder.Entity<ReportSnapshot>().HasOne(x => x.GeneratedBy).WithMany().HasForeignKey(x => x.GeneratedById);
        builder.Entity<ReportSnapshot>().HasOne(x => x.PublishedToClientBy).WithMany().HasForeignKey(x => x.PublishedToClientById);

        foreach (var (type, actorProperty) in new[]
        {
            (typeof(ExpenseDocumentLink), "LinkedById"), (typeof(ExpenseHistory), "ActorId"),
            (typeof(HandoverDocumentLink), "LinkedById"), (typeof(HandoverInspectionLink), "LinkedById"),
            (typeof(HandoverHistory), "ActorId"), (typeof(ChecklistTemplateVersion), "PublishedById"),
            (typeof(Task12AuditLog), "ActorId")
        })
            builder.Entity(type).HasOne(typeof(ApplicationUser), null).WithMany().HasForeignKey(actorProperty);

        var types = new HashSet<Type>
        {
            typeof(ProjectExpense), typeof(ProjectHandover), typeof(ProjectBudgetVersion), typeof(ProjectBudgetAllocation),
            typeof(ExpenseDocumentLink), typeof(ExpenseHistory), typeof(ChecklistTemplateVersion), typeof(HandoverItem),
            typeof(HandoverChecklistItem), typeof(HandoverDocumentLink), typeof(HandoverInspectionLink),
            typeof(HandoverHistory), typeof(ReportSnapshot), typeof(Task12AuditLog)
        };
        foreach (var entity in builder.Model.GetEntityTypes().Where(x => types.Contains(x.ClrType)))
            foreach (var foreignKey in entity.GetForeignKeys())
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
