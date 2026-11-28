using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task12CostHandoverReporting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_ProjectId",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_ProjectId",
                table: "ProjectExpenses");

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Projects",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "VND");

            migrationBuilder.AddColumn<string>(
                name: "AcceptedById",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedReceiverId",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChecklistTemplateVersionId",
                table: "ProjectHandovers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HandoverCode",
                table: "ProjectHandovers",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HandoverType",
                table: "ProjectHandovers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ReceiverOrganizationSnapshot",
                table: "ProjectHandovers",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiverRoleSnapshot",
                table: "ProjectHandovers",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "ProjectHandovers",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RowVersion",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "ProjectHandovers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupplementOfHandoverId",
                table: "ProjectHandovers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedById",
                table: "ProjectHandovers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkItemId",
                table: "ProjectHandovers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoryType",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmedById",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CorrectionDirection",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CorrectionOfExpenseId",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "ProjectExpenses",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "VND");

            migrationBuilder.AddColumn<int>(
                name: "Discipline",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExpenseCode",
                table: "ProjectExpenses",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "ProjectExpenses",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RowVersion",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TaskId",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedById",
                table: "ProjectExpenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkItemId",
                table: "ProjectExpenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChecklistTemplateVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    HandoverType = table.Column<int>(type: "INTEGER", nullable: false),
                    VersionNo = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinitionJson = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: false),
                    PublishedById = table.Column<string>(type: "TEXT", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChecklistTemplateVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChecklistTemplateVersions_AspNetUsers_PublishedById",
                        column: x => x.PublishedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChecklistTemplateVersions_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseDocumentLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectExpenseId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentVersionId = table.Column<int>(type: "INTEGER", nullable: false),
                    LinkedById = table.Column<string>(type: "TEXT", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseDocumentLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseDocumentLinks_AspNetUsers_LinkedById",
                        column: x => x.LinkedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseDocumentLinks_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseDocumentLinks_ProjectDocuments_ProjectDocumentId",
                        column: x => x.ProjectDocumentId,
                        principalTable: "ProjectDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseDocumentLinks_ProjectExpenses_ProjectExpenseId",
                        column: x => x.ProjectExpenseId,
                        principalTable: "ProjectExpenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectExpenseId = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FromStatus = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    ToStatus = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    AmountSnapshot = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    ActorId = table.Column<string>(type: "TEXT", nullable: false),
                    ActorNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseHistories_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseHistories_ProjectExpenses_ProjectExpenseId",
                        column: x => x.ProjectExpenseId,
                        principalTable: "ProjectExpenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HandoverChecklistItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectHandoverId = table.Column<int>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemTitle = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    IsMandatory = table.Column<bool>(type: "INTEGER", nullable: false),
                    Domain = table.Column<int>(type: "INTEGER", nullable: false),
                    RequiredDocumentRole = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    CheckStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    EvidenceNote = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CheckedById = table.Column<string>(type: "TEXT", nullable: true),
                    CheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoverChecklistItems", x => x.Id);
                    table.CheckConstraint("CK_Task12_Checklist", "\"CheckStatus\" BETWEEN 0 AND 2 AND \"Domain\" BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_HandoverChecklistItems_AspNetUsers_CheckedById",
                        column: x => x.CheckedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverChecklistItems_ProjectHandovers_ProjectHandoverId",
                        column: x => x.ProjectHandoverId,
                        principalTable: "ProjectHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HandoverDocumentLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectHandoverId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentVersionId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentRole = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    LinkedById = table.Column<string>(type: "TEXT", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoverDocumentLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HandoverDocumentLinks_AspNetUsers_LinkedById",
                        column: x => x.LinkedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverDocumentLinks_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverDocumentLinks_ProjectDocuments_ProjectDocumentId",
                        column: x => x.ProjectDocumentId,
                        principalTable: "ProjectDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverDocumentLinks_ProjectHandovers_ProjectHandoverId",
                        column: x => x.ProjectHandoverId,
                        principalTable: "ProjectHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HandoverHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectHandoverId = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FromStatus = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    ToStatus = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    ActorId = table.Column<string>(type: "TEXT", nullable: false),
                    ActorNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoverHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HandoverHistories_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverHistories_ProjectHandovers_ProjectHandoverId",
                        column: x => x.ProjectHandoverId,
                        principalTable: "ProjectHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HandoverInspectionLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectHandoverId = table.Column<int>(type: "INTEGER", nullable: false),
                    InspectionRequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    LinkedById = table.Column<string>(type: "TEXT", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoverInspectionLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HandoverInspectionLinks_AspNetUsers_LinkedById",
                        column: x => x.LinkedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverInspectionLinks_InspectionRequests_InspectionRequestId",
                        column: x => x.InspectionRequestId,
                        principalTable: "InspectionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverInspectionLinks_ProjectHandovers_ProjectHandoverId",
                        column: x => x.ProjectHandoverId,
                        principalTable: "ProjectHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HandoverItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectHandoverId = table.Column<int>(type: "INTEGER", nullable: false),
                    WorkItemId = table.Column<int>(type: "INTEGER", nullable: true),
                    TaskId = table.Column<int>(type: "INTEGER", nullable: true),
                    ItemDescription = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    DeliveredQuantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HandoverItems", x => x.Id);
                    table.CheckConstraint("CK_Task12_DeliveredQuantity", "\"DeliveredQuantity\" IS NULL OR cpms_valid_task12_amount(\"DeliveredQuantity\", 1)");
                    table.CheckConstraint("CK_Task12_HandoverItem", "\"WorkItemId\" IS NOT NULL OR \"TaskId\" IS NOT NULL OR length(trim(\"ItemDescription\")) > 0");
                    table.ForeignKey(
                        name: "FK_HandoverItems_ProjectHandovers_ProjectHandoverId",
                        column: x => x.ProjectHandoverId,
                        principalTable: "ProjectHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverItems_Tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HandoverItems_WorkItems_WorkItemId",
                        column: x => x.WorkItemId,
                        principalTable: "WorkItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectBudgetVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    VersionNo = table.Column<int>(type: "INTEGER", nullable: false),
                    CurrencyCode = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TotalBudgetAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    EffectiveDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ChangeReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreatedById = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ApprovedById = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBudgetVersions", x => x.Id);
                    table.CheckConstraint("CK_Task12_BudgetAmount", "cpms_valid_task12_amount(\"TotalBudgetAmount\", 1)");
                    table.CheckConstraint("CK_Task12_BudgetStatus", "\"Status\" BETWEEN 0 AND 2 AND \"VersionNo\" > 0");
                    table.ForeignKey(
                        name: "FK_ProjectBudgetVersions_AspNetUsers_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectBudgetVersions_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectBudgetVersions_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReportType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PeriodStartUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PeriodEndUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FilterCriteriaJson = table.Column<string>(type: "TEXT", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                    IncludesFinancialData = table.Column<bool>(type: "INTEGER", nullable: false),
                    GeneratedById = table.Column<string>(type: "TEXT", nullable: false),
                    GeneratedByNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    GeneratedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PublishedToClientById = table.Column<string>(type: "TEXT", nullable: true),
                    PublishedToClientAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PublicationReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportSnapshots_AspNetUsers_GeneratedById",
                        column: x => x.GeneratedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSnapshots_AspNetUsers_PublishedToClientById",
                        column: x => x.PublishedToClientById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSnapshots_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectBudgetAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BudgetVersionId = table.Column<int>(type: "INTEGER", nullable: false),
                    WorkItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    CategoryType = table.Column<int>(type: "INTEGER", nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBudgetAllocations", x => x.Id);
                    table.CheckConstraint("CK_Task12_Allocation", "cpms_valid_task12_amount(\"AllocatedAmount\", 1) AND \"CategoryType\" BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_ProjectBudgetAllocations_ProjectBudgetVersions_BudgetVersionId",
                        column: x => x.BudgetVersionId,
                        principalTable: "ProjectBudgetVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectBudgetAllocations_WorkItems_WorkItemId",
                        column: x => x.WorkItemId,
                        principalTable: "WorkItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_AcceptedById",
                table: "ProjectHandovers",
                column: "AcceptedById");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_AssignedReceiverId",
                table: "ProjectHandovers",
                column: "AssignedReceiverId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_ChecklistTemplateVersionId",
                table: "ProjectHandovers",
                column: "ChecklistTemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_ProjectId_HandoverCode",
                table: "ProjectHandovers",
                columns: new[] { "ProjectId", "HandoverCode" },
                unique: true,
                filter: "\"HandoverCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_SupplementOfHandoverId",
                table: "ProjectHandovers",
                column: "SupplementOfHandoverId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_WorkItemId",
                table: "ProjectHandovers",
                column: "WorkItemId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_HandoverConfirmation",
                table: "ProjectHandovers",
                sql: "\"Status\" IS NULL OR (\"Status\" = 2 AND \"IsConfirmed\" = 1) OR (\"Status\" <> 2 AND \"IsConfirmed\" = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_HandoverStatus",
                table: "ProjectHandovers",
                sql: "\"Status\" IS NULL OR \"Status\" BETWEEN 0 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_HandoverType",
                table: "ProjectHandovers",
                sql: "\"HandoverType\" IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_ConfirmedById",
                table: "ProjectExpenses",
                column: "ConfirmedById");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_CorrectionOfExpenseId",
                table: "ProjectExpenses",
                column: "CorrectionOfExpenseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_ProjectId_ExpenseCode",
                table: "ProjectExpenses",
                columns: new[] { "ProjectId", "ExpenseCode" },
                unique: true,
                filter: "\"ExpenseCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_TaskId",
                table: "ProjectExpenses",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_WorkItemId",
                table: "ProjectExpenses",
                column: "WorkItemId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_Correction",
                table: "ProjectExpenses",
                sql: "(\"CorrectionOfExpenseId\" IS NULL AND \"CorrectionDirection\" IS NULL) OR (\"CorrectionOfExpenseId\" IS NOT NULL AND \"CorrectionOfExpenseId\" <> \"Id\" AND \"CorrectionDirection\" IN (0, 1))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_ExpenseAmount",
                table: "ProjectExpenses",
                sql: "\"Status\" IS NULL OR cpms_valid_task12_amount(\"Amount\", 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_ExpenseCategory",
                table: "ProjectExpenses",
                sql: "\"CategoryType\" IS NULL OR \"CategoryType\" BETWEEN 0 AND 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_ExpenseDiscipline",
                table: "ProjectExpenses",
                sql: "\"Discipline\" IS NULL OR \"Discipline\" BETWEEN 0 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Task12_ExpenseStatus",
                table: "ProjectExpenses",
                sql: "\"Status\" IS NULL OR \"Status\" BETWEEN 0 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_ChecklistTemplateVersions_ProjectId_HandoverType_VersionNo",
                table: "ChecklistTemplateVersions",
                columns: new[] { "ProjectId", "HandoverType", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChecklistTemplateVersions_PublishedById",
                table: "ChecklistTemplateVersions",
                column: "PublishedById");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseDocumentLinks_DocumentVersionId",
                table: "ExpenseDocumentLinks",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseDocumentLinks_LinkedById",
                table: "ExpenseDocumentLinks",
                column: "LinkedById");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseDocumentLinks_ProjectDocumentId",
                table: "ExpenseDocumentLinks",
                column: "ProjectDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseDocumentLinks_ProjectExpenseId_DocumentVersionId",
                table: "ExpenseDocumentLinks",
                columns: new[] { "ProjectExpenseId", "DocumentVersionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseHistories_ActorId",
                table: "ExpenseHistories",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseHistories_ProjectExpenseId",
                table: "ExpenseHistories",
                column: "ProjectExpenseId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverChecklistItems_CheckedById",
                table: "HandoverChecklistItems",
                column: "CheckedById");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverChecklistItems_ProjectHandoverId",
                table: "HandoverChecklistItems",
                column: "ProjectHandoverId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverDocumentLinks_DocumentVersionId",
                table: "HandoverDocumentLinks",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverDocumentLinks_LinkedById",
                table: "HandoverDocumentLinks",
                column: "LinkedById");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverDocumentLinks_ProjectDocumentId",
                table: "HandoverDocumentLinks",
                column: "ProjectDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverDocumentLinks_ProjectHandoverId_DocumentVersionId_DocumentRole",
                table: "HandoverDocumentLinks",
                columns: new[] { "ProjectHandoverId", "DocumentVersionId", "DocumentRole" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HandoverHistories_ActorId",
                table: "HandoverHistories",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverHistories_ProjectHandoverId",
                table: "HandoverHistories",
                column: "ProjectHandoverId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverInspectionLinks_InspectionRequestId",
                table: "HandoverInspectionLinks",
                column: "InspectionRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverInspectionLinks_LinkedById",
                table: "HandoverInspectionLinks",
                column: "LinkedById");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverInspectionLinks_ProjectHandoverId_InspectionRequestId",
                table: "HandoverInspectionLinks",
                columns: new[] { "ProjectHandoverId", "InspectionRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HandoverItems_ProjectHandoverId",
                table: "HandoverItems",
                column: "ProjectHandoverId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverItems_TaskId",
                table: "HandoverItems",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_HandoverItems_WorkItemId",
                table: "HandoverItems",
                column: "WorkItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBudgetAllocations_BudgetVersionId_WorkItemId_CategoryType",
                table: "ProjectBudgetAllocations",
                columns: new[] { "BudgetVersionId", "WorkItemId", "CategoryType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBudgetAllocations_WorkItemId",
                table: "ProjectBudgetAllocations",
                column: "WorkItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBudgetVersions_ApprovedById",
                table: "ProjectBudgetVersions",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBudgetVersions_CreatedById",
                table: "ProjectBudgetVersions",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBudgetVersions_ProjectId_VersionNo",
                table: "ProjectBudgetVersions",
                columns: new[] { "ProjectId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportSnapshots_GeneratedById",
                table: "ReportSnapshots",
                column: "GeneratedById");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSnapshots_ProjectId",
                table: "ReportSnapshots",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSnapshots_PublishedToClientById",
                table: "ReportSnapshots",
                column: "PublishedToClientById");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectExpenses_AspNetUsers_ConfirmedById",
                table: "ProjectExpenses",
                column: "ConfirmedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectExpenses_ProjectExpenses_CorrectionOfExpenseId",
                table: "ProjectExpenses",
                column: "CorrectionOfExpenseId",
                principalTable: "ProjectExpenses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectExpenses_Tasks_TaskId",
                table: "ProjectExpenses",
                column: "TaskId",
                principalTable: "Tasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectExpenses_WorkItems_WorkItemId",
                table: "ProjectExpenses",
                column: "WorkItemId",
                principalTable: "WorkItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectHandovers_AspNetUsers_AcceptedById",
                table: "ProjectHandovers",
                column: "AcceptedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectHandovers_AspNetUsers_AssignedReceiverId",
                table: "ProjectHandovers",
                column: "AssignedReceiverId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectHandovers_ChecklistTemplateVersions_ChecklistTemplateVersionId",
                table: "ProjectHandovers",
                column: "ChecklistTemplateVersionId",
                principalTable: "ChecklistTemplateVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectHandovers_ProjectHandovers_SupplementOfHandoverId",
                table: "ProjectHandovers",
                column: "SupplementOfHandoverId",
                principalTable: "ProjectHandovers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectHandovers_WorkItems_WorkItemId",
                table: "ProjectHandovers",
                column: "WorkItemId",
                principalTable: "WorkItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectExpenses_AspNetUsers_ConfirmedById",
                table: "ProjectExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectExpenses_ProjectExpenses_CorrectionOfExpenseId",
                table: "ProjectExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectExpenses_Tasks_TaskId",
                table: "ProjectExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectExpenses_WorkItems_WorkItemId",
                table: "ProjectExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectHandovers_AspNetUsers_AcceptedById",
                table: "ProjectHandovers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectHandovers_AspNetUsers_AssignedReceiverId",
                table: "ProjectHandovers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectHandovers_ChecklistTemplateVersions_ChecklistTemplateVersionId",
                table: "ProjectHandovers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectHandovers_ProjectHandovers_SupplementOfHandoverId",
                table: "ProjectHandovers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectHandovers_WorkItems_WorkItemId",
                table: "ProjectHandovers");

            migrationBuilder.DropTable(
                name: "ChecklistTemplateVersions");

            migrationBuilder.DropTable(
                name: "ExpenseDocumentLinks");

            migrationBuilder.DropTable(
                name: "ExpenseHistories");

            migrationBuilder.DropTable(
                name: "HandoverChecklistItems");

            migrationBuilder.DropTable(
                name: "HandoverDocumentLinks");

            migrationBuilder.DropTable(
                name: "HandoverHistories");

            migrationBuilder.DropTable(
                name: "HandoverInspectionLinks");

            migrationBuilder.DropTable(
                name: "HandoverItems");

            migrationBuilder.DropTable(
                name: "ProjectBudgetAllocations");

            migrationBuilder.DropTable(
                name: "ReportSnapshots");

            migrationBuilder.DropTable(
                name: "ProjectBudgetVersions");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_AcceptedById",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_AssignedReceiverId",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_ChecklistTemplateVersionId",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_ProjectId_HandoverCode",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_SupplementOfHandoverId",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectHandovers_WorkItemId",
                table: "ProjectHandovers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_HandoverConfirmation",
                table: "ProjectHandovers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_HandoverStatus",
                table: "ProjectHandovers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_HandoverType",
                table: "ProjectHandovers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_ConfirmedById",
                table: "ProjectExpenses");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_CorrectionOfExpenseId",
                table: "ProjectExpenses");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_ProjectId_ExpenseCode",
                table: "ProjectExpenses");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_TaskId",
                table: "ProjectExpenses");

            migrationBuilder.DropIndex(
                name: "IX_ProjectExpenses_WorkItemId",
                table: "ProjectExpenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_Correction",
                table: "ProjectExpenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_ExpenseAmount",
                table: "ProjectExpenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_ExpenseCategory",
                table: "ProjectExpenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_ExpenseDiscipline",
                table: "ProjectExpenses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Task12_ExpenseStatus",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "AcceptedById",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "AssignedReceiverId",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "ChecklistTemplateVersionId",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "HandoverCode",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "HandoverType",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "ReceiverOrganizationSnapshot",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "ReceiverRoleSnapshot",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "SupplementOfHandoverId",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "UpdatedById",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "WorkItemId",
                table: "ProjectHandovers");

            migrationBuilder.DropColumn(
                name: "CategoryType",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "ConfirmedById",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "CorrectionDirection",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "CorrectionOfExpenseId",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "Discipline",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "ExpenseCode",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "TaskId",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "UpdatedById",
                table: "ProjectExpenses");

            migrationBuilder.DropColumn(
                name: "WorkItemId",
                table: "ProjectExpenses");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHandovers_ProjectId",
                table: "ProjectHandovers",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectExpenses_ProjectId",
                table: "ProjectExpenses",
                column: "ProjectId");
        }
    }
}
