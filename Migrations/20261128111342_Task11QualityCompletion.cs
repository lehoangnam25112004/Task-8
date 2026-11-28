using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task11QualityCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignedToId",
                table: "RfiRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "RfiRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedById",
                table: "RfiRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueAt",
                table: "RfiRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMaterialsRelated",
                table: "RfiRequests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RfiCode",
                table: "RfiRequests",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RowVersion",
                table: "RfiRequests",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "AcceptanceDocumentVersionId",
                table: "InspectionRequests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AcceptanceNote",
                table: "InspectionRequests",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcceptedAt",
                table: "InspectionRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AcceptedById",
                table: "InspectionRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedAcceptanceToId",
                table: "InspectionRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChecklistSummary",
                table: "InspectionRequests",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InspectionCode",
                table: "InspectionRequests",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMaterialsRelated",
                table: "InspectionRequests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LocationArea",
                table: "InspectionRequests",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RowVersion",
                table: "InspectionRequests",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "ScheduledAt",
                table: "InspectionRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActionType",
                table: "InspectionHistories",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActorDisplayName",
                table: "InspectionHistories",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrectiveActionSnapshot",
                table: "InspectionHistories",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FromResult",
                table: "InspectionHistories",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SummaryVietnamese",
                table: "InspectionHistories",
                type: "TEXT",
                maxLength: 6000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ToResult",
                table: "InspectionHistories",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Category",
                table: "Incidents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueAt",
                table: "Incidents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IncidentCode",
                table: "Incidents",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInternal",
                table: "Incidents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LocationArea",
                table: "Incidents",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OccurredAt",
                table: "Incidents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RootCause",
                table: "Incidents",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RowVersion",
                table: "Incidents",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Severity",
                table: "Incidents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "IncidentHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IncidentId = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 6000, nullable: true),
                    ChangedById = table.Column<string>(type: "TEXT", nullable: false),
                    ActorDisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IncidentHistories_AspNetUsers_ChangedById",
                        column: x => x.ChangedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IncidentHistories_Incidents_IncidentId",
                        column: x => x.IncidentId,
                        principalTable: "Incidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PunchListItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IncidentId = table.Column<int>(type: "INTEGER", nullable: true),
                    InspectionRequestId = table.Column<int>(type: "INTEGER", nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    AssignedToId = table.Column<string>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Resolution = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    VerificationNote = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    VerifiedById = table.Column<string>(type: "TEXT", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PunchListItems", x => x.Id);
                    table.CheckConstraint("CK_PunchListItem_Parent", "(IncidentId IS NOT NULL) + (InspectionRequestId IS NOT NULL) = 1");
                    table.ForeignKey(
                        name: "FK_PunchListItems_AspNetUsers_AssignedToId",
                        column: x => x.AssignedToId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PunchListItems_AspNetUsers_VerifiedById",
                        column: x => x.VerifiedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PunchListItems_Incidents_IncidentId",
                        column: x => x.IncidentId,
                        principalTable: "Incidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PunchListItems_InspectionRequests_InspectionRequestId",
                        column: x => x.InspectionRequestId,
                        principalTable: "InspectionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QualityDocumentLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IncidentId = table.Column<int>(type: "INTEGER", nullable: true),
                    RfiRequestId = table.Column<int>(type: "INTEGER", nullable: true),
                    InspectionRequestId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProjectDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentVersionId = table.Column<int>(type: "INTEGER", nullable: false),
                    LinkedById = table.Column<string>(type: "TEXT", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    LinkedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityDocumentLinks", x => x.Id);
                    table.CheckConstraint("CK_QualityDocumentLink_Parent", "(IncidentId IS NOT NULL) + (RfiRequestId IS NOT NULL) + (InspectionRequestId IS NOT NULL) = 1");
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_AspNetUsers_LinkedById",
                        column: x => x.LinkedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_Incidents_IncidentId",
                        column: x => x.IncidentId,
                        principalTable: "Incidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_InspectionRequests_InspectionRequestId",
                        column: x => x.InspectionRequestId,
                        principalTable: "InspectionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_ProjectDocuments_ProjectDocumentId",
                        column: x => x.ProjectDocumentId,
                        principalTable: "ProjectDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QualityDocumentLinks_RfiRequests_RfiRequestId",
                        column: x => x.RfiRequestId,
                        principalTable: "RfiRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfiHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RfiRequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 6000, nullable: true),
                    ChangedById = table.Column<string>(type: "TEXT", nullable: false),
                    ActorDisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RfiHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfiHistories_AspNetUsers_ChangedById",
                        column: x => x.ChangedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfiHistories_RfiRequests_RfiRequestId",
                        column: x => x.RfiRequestId,
                        principalTable: "RfiRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfiResponses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RfiRequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionNo = table.Column<int>(type: "INTEGER", nullable: false),
                    ResponseText = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    RespondedById = table.Column<string>(type: "TEXT", nullable: true),
                    ActorDisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsAccepted = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsLegacy = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RfiResponses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfiResponses_AspNetUsers_RespondedById",
                        column: x => x.RespondedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfiResponses_RfiRequests_RfiRequestId",
                        column: x => x.RfiRequestId,
                        principalTable: "RfiRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfiTaskLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RfiRequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    TaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RfiTaskLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfiTaskLinks_RfiRequests_RfiRequestId",
                        column: x => x.RfiRequestId,
                        principalTable: "RfiRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfiTaskLinks_Tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PunchListHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PunchListItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    ChangedById = table.Column<string>(type: "TEXT", nullable: false),
                    ActorDisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PunchListHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PunchListHistories_AspNetUsers_ChangedById",
                        column: x => x.ChangedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PunchListHistories_PunchListItems_PunchListItemId",
                        column: x => x.PunchListItemId,
                        principalTable: "PunchListItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RfiRequests_AssignedToId",
                table: "RfiRequests",
                column: "AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_RfiRequests_ClosedById",
                table: "RfiRequests",
                column: "ClosedById");

            migrationBuilder.CreateIndex(
                name: "IX_RfiRequests_ProjectId_RfiCode",
                table: "RfiRequests",
                columns: new[] { "ProjectId", "RfiCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRequests_AcceptanceDocumentVersionId",
                table: "InspectionRequests",
                column: "AcceptanceDocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRequests_AcceptedById",
                table: "InspectionRequests",
                column: "AcceptedById");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRequests_AssignedAcceptanceToId",
                table: "InspectionRequests",
                column: "AssignedAcceptanceToId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRequests_ProjectId_InspectionCode",
                table: "InspectionRequests",
                columns: new[] { "ProjectId", "InspectionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incidents_ProjectId_IncidentCode",
                table: "Incidents",
                columns: new[] { "ProjectId", "IncidentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IncidentHistories_ChangedById",
                table: "IncidentHistories",
                column: "ChangedById");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentHistories_IncidentId",
                table: "IncidentHistories",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListHistories_ChangedById",
                table: "PunchListHistories",
                column: "ChangedById");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListHistories_PunchListItemId",
                table: "PunchListHistories",
                column: "PunchListItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListItems_AssignedToId",
                table: "PunchListItems",
                column: "AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListItems_IncidentId",
                table: "PunchListItems",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListItems_InspectionRequestId",
                table: "PunchListItems",
                column: "InspectionRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_PunchListItems_VerifiedById",
                table: "PunchListItems",
                column: "VerifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_DocumentVersionId",
                table: "QualityDocumentLinks",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_IncidentId",
                table: "QualityDocumentLinks",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_InspectionRequestId",
                table: "QualityDocumentLinks",
                column: "InspectionRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_LinkedById",
                table: "QualityDocumentLinks",
                column: "LinkedById");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_ProjectDocumentId",
                table: "QualityDocumentLinks",
                column: "ProjectDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityDocumentLinks_RfiRequestId",
                table: "QualityDocumentLinks",
                column: "RfiRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_RfiHistories_ChangedById",
                table: "RfiHistories",
                column: "ChangedById");

            migrationBuilder.CreateIndex(
                name: "IX_RfiHistories_RfiRequestId",
                table: "RfiHistories",
                column: "RfiRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_RfiResponses_RespondedById",
                table: "RfiResponses",
                column: "RespondedById");

            migrationBuilder.CreateIndex(
                name: "IX_RfiResponses_RfiRequestId_RevisionNo",
                table: "RfiResponses",
                columns: new[] { "RfiRequestId", "RevisionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfiTaskLinks_RfiRequestId_TaskId",
                table: "RfiTaskLinks",
                columns: new[] { "RfiRequestId", "TaskId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfiTaskLinks_TaskId",
                table: "RfiTaskLinks",
                column: "TaskId");

            migrationBuilder.AddForeignKey(
                name: "FK_InspectionRequests_AspNetUsers_AcceptedById",
                table: "InspectionRequests",
                column: "AcceptedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InspectionRequests_AspNetUsers_AssignedAcceptanceToId",
                table: "InspectionRequests",
                column: "AssignedAcceptanceToId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InspectionRequests_DocumentVersions_AcceptanceDocumentVersionId",
                table: "InspectionRequests",
                column: "AcceptanceDocumentVersionId",
                principalTable: "DocumentVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RfiRequests_AspNetUsers_AssignedToId",
                table: "RfiRequests",
                column: "AssignedToId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RfiRequests_AspNetUsers_ClosedById",
                table: "RfiRequests",
                column: "ClosedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                INSERT INTO "RfiResponses"
                    ("RfiRequestId", "RevisionNo", "ResponseText", "RespondedById",
                     "ActorDisplayName", "RespondedAt", "IsAccepted", "IsLegacy")
                SELECT r."Id", 1, r."Response", r."RespondedById",
                    COALESCE(NULLIF(TRIM(u."FullName"), ''), u."UserName", u."Email",
                             r."RespondedById", 'Không xác định (legacy)'),
                    r."RespondedAt", CASE WHEN r."Status" = 2 THEN 1 ELSE 0 END, 1
                FROM "RfiRequests" r
                LEFT JOIN "AspNetUsers" u ON u."Id" = r."RespondedById"
                WHERE r."Response" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InspectionRequests_AspNetUsers_AcceptedById",
                table: "InspectionRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_InspectionRequests_AspNetUsers_AssignedAcceptanceToId",
                table: "InspectionRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_InspectionRequests_DocumentVersions_AcceptanceDocumentVersionId",
                table: "InspectionRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_RfiRequests_AspNetUsers_AssignedToId",
                table: "RfiRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_RfiRequests_AspNetUsers_ClosedById",
                table: "RfiRequests");

            migrationBuilder.DropTable(
                name: "IncidentHistories");

            migrationBuilder.DropTable(
                name: "PunchListHistories");

            migrationBuilder.DropTable(
                name: "QualityDocumentLinks");

            migrationBuilder.DropTable(
                name: "RfiHistories");

            migrationBuilder.DropTable(
                name: "RfiResponses");

            migrationBuilder.DropTable(
                name: "RfiTaskLinks");

            migrationBuilder.DropTable(
                name: "PunchListItems");

            migrationBuilder.DropIndex(
                name: "IX_RfiRequests_AssignedToId",
                table: "RfiRequests");

            migrationBuilder.DropIndex(
                name: "IX_RfiRequests_ClosedById",
                table: "RfiRequests");

            migrationBuilder.DropIndex(
                name: "IX_RfiRequests_ProjectId_RfiCode",
                table: "RfiRequests");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRequests_AcceptanceDocumentVersionId",
                table: "InspectionRequests");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRequests_AcceptedById",
                table: "InspectionRequests");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRequests_AssignedAcceptanceToId",
                table: "InspectionRequests");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRequests_ProjectId_InspectionCode",
                table: "InspectionRequests");

            migrationBuilder.DropIndex(
                name: "IX_Incidents_ProjectId_IncidentCode",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "AssignedToId",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "ClosedById",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "IsMaterialsRelated",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "RfiCode",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "RfiRequests");

            migrationBuilder.DropColumn(
                name: "AcceptanceDocumentVersionId",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "AcceptanceNote",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "AcceptedById",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "AssignedAcceptanceToId",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "ChecklistSummary",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "InspectionCode",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "IsMaterialsRelated",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "LocationArea",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "ScheduledAt",
                table: "InspectionRequests");

            migrationBuilder.DropColumn(
                name: "ActionType",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "ActorDisplayName",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "CorrectiveActionSnapshot",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "FromResult",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "SummaryVietnamese",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "ToResult",
                table: "InspectionHistories");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "IncidentCode",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "IsInternal",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "LocationArea",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "OccurredAt",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "RootCause",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "Severity",
                table: "Incidents");
        }
    }
}
