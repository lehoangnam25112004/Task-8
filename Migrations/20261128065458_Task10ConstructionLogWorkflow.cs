using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task10ConstructionLogWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedById",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmedById",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsLateEntry",
                table: "ConstructionLogs",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LateReason",
                table: "ConstructionLogs",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LogCode",
                table: "ConstructionLogs",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RowVersion",
                table: "ConstructionLogs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "ShiftName",
                table: "ConstructionLogs",
                type: "TEXT",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SiteArea",
                table: "ConstructionLogs",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "ConstructionLogs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedById",
                table: "ConstructionLogs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WeatherCondition",
                table: "ConstructionLogs",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConstructionLogActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    TaskId = table.Column<int>(type: "INTEGER", nullable: true),
                    WorkItemId = table.Column<int>(type: "INTEGER", nullable: true),
                    ActivityDescription = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    LocationDetail = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    StartTime = table.Column<TimeSpan>(type: "TEXT", nullable: true),
                    EndTime = table.Column<TimeSpan>(type: "TEXT", nullable: true),
                    PlannedQuantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    ActualQuantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    ExecutionStatus = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogActivities_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConstructionLogActivities_Tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogActivities_WorkItems_WorkItemId",
                        column: x => x.WorkItemId,
                        principalTable: "WorkItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConstructionLogAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 260, nullable: false),
                    StorageName = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FileSize = table.Column<long>(type: "INTEGER", nullable: false),
                    Caption = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UploadedById = table.Column<string>(type: "TEXT", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogAttachments_AspNetUsers_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogAttachments_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConstructionLogAttachments_ProjectDocuments_ProjectDocumentId",
                        column: x => x.ProjectDocumentId,
                        principalTable: "ProjectDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConstructionLogEquipments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    EquipmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    EquipmentAssignmentId = table.Column<int>(type: "INTEGER", nullable: true),
                    EquipmentNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    OperatingHours = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    DowntimeHours = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    ConditionStatus = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    StopReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogEquipments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogEquipments_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConstructionLogEquipments_EquipmentAssignments_EquipmentAssignmentId",
                        column: x => x.EquipmentAssignmentId,
                        principalTable: "EquipmentAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogEquipments_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConstructionLogHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    ActorId = table.Column<string>(type: "TEXT", nullable: false),
                    ActorNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    SummaryVietnamese = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    SnapshotJson = table.Column<string>(type: "TEXT", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogHistories_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogHistories_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConstructionLogMaterials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    MaterialId = table.Column<int>(type: "INTEGER", nullable: true),
                    MaterialTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    MaterialNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    QuantityUsed = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UsageType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogMaterials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogMaterials_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConstructionLogMaterials_MaterialTransactions_MaterialTransactionId",
                        column: x => x.MaterialTransactionId,
                        principalTable: "MaterialTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogMaterials_Materials_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConstructionLogWorkforces",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConstructionLogId = table.Column<int>(type: "INTEGER", nullable: false),
                    ConstructionTeamId = table.Column<int>(type: "INTEGER", nullable: true),
                    EmployeeId = table.Column<int>(type: "INTEGER", nullable: true),
                    EmployeeNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    RoleOrTrade = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Headcount = table.Column<int>(type: "INTEGER", nullable: false),
                    AbsentCount = table.Column<int>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConstructionLogWorkforces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConstructionLogWorkforces_ConstructionLogs_ConstructionLogId",
                        column: x => x.ConstructionLogId,
                        principalTable: "ConstructionLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConstructionLogWorkforces_ConstructionTeams_ConstructionTeamId",
                        column: x => x.ConstructionTeamId,
                        principalTable: "ConstructionTeams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConstructionLogWorkforces_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogs_ApprovedById",
                table: "ConstructionLogs",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogs_ConfirmedById",
                table: "ConstructionLogs",
                column: "ConfirmedById");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogs_LogCode",
                table: "ConstructionLogs",
                column: "LogCode",
                unique: true,
                filter: "[LogCode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogs_UpdatedById",
                table: "ConstructionLogs",
                column: "UpdatedById");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogActivities_ConstructionLogId",
                table: "ConstructionLogActivities",
                column: "ConstructionLogId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogActivities_TaskId",
                table: "ConstructionLogActivities",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogActivities_WorkItemId",
                table: "ConstructionLogActivities",
                column: "WorkItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogAttachments_ConstructionLogId",
                table: "ConstructionLogAttachments",
                column: "ConstructionLogId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogAttachments_ProjectDocumentId",
                table: "ConstructionLogAttachments",
                column: "ProjectDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogAttachments_UploadedById",
                table: "ConstructionLogAttachments",
                column: "UploadedById");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogEquipments_ConstructionLogId",
                table: "ConstructionLogEquipments",
                column: "ConstructionLogId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogEquipments_EquipmentAssignmentId",
                table: "ConstructionLogEquipments",
                column: "EquipmentAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogEquipments_EquipmentId",
                table: "ConstructionLogEquipments",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogHistories_ActorId",
                table: "ConstructionLogHistories",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogHistories_ConstructionLogId_OccurredAt",
                table: "ConstructionLogHistories",
                columns: new[] { "ConstructionLogId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogMaterials_ConstructionLogId",
                table: "ConstructionLogMaterials",
                column: "ConstructionLogId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogMaterials_MaterialId",
                table: "ConstructionLogMaterials",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogMaterials_MaterialTransactionId",
                table: "ConstructionLogMaterials",
                column: "MaterialTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogWorkforces_ConstructionLogId",
                table: "ConstructionLogWorkforces",
                column: "ConstructionLogId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogWorkforces_ConstructionTeamId",
                table: "ConstructionLogWorkforces",
                column: "ConstructionTeamId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogWorkforces_EmployeeId",
                table: "ConstructionLogWorkforces",
                column: "EmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_ApprovedById",
                table: "ConstructionLogs",
                column: "ApprovedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_ConfirmedById",
                table: "ConstructionLogs",
                column: "ConfirmedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_UpdatedById",
                table: "ConstructionLogs",
                column: "UpdatedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_ApprovedById",
                table: "ConstructionLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_ConfirmedById",
                table: "ConstructionLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionLogs_AspNetUsers_UpdatedById",
                table: "ConstructionLogs");

            migrationBuilder.DropTable(
                name: "ConstructionLogActivities");

            migrationBuilder.DropTable(
                name: "ConstructionLogAttachments");

            migrationBuilder.DropTable(
                name: "ConstructionLogEquipments");

            migrationBuilder.DropTable(
                name: "ConstructionLogHistories");

            migrationBuilder.DropTable(
                name: "ConstructionLogMaterials");

            migrationBuilder.DropTable(
                name: "ConstructionLogWorkforces");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionLogs_ApprovedById",
                table: "ConstructionLogs");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionLogs_ConfirmedById",
                table: "ConstructionLogs");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionLogs_LogCode",
                table: "ConstructionLogs");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionLogs_UpdatedById",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "ApprovedById",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "ConfirmedById",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "IsLateEntry",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "LateReason",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "LogCode",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "ShiftName",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "SiteArea",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "UpdatedById",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "WeatherCondition",
                table: "ConstructionLogs");
        }
    }
}
