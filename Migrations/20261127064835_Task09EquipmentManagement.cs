using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task09EquipmentManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE "__Task09EquipmentCodeValidation" (
                    "DuplicateCount" INTEGER NOT NULL CHECK ("DuplicateCount" = 0)
                );
                INSERT INTO "__Task09EquipmentCodeValidation" ("DuplicateCount")
                SELECT COUNT(*) FROM (
                    SELECT cpms_normalize_employee_code("EquipmentCode")
                    FROM "Equipment"
                    GROUP BY cpms_normalize_employee_code("EquipmentCode")
                    HAVING COUNT(*) > 1
                );
                DROP TABLE "__Task09EquipmentCodeValidation";
                CREATE TRIGGER "TR_Equipment_NormalizedCode_Insert"
                BEFORE INSERT ON "Equipment"
                WHEN EXISTS (
                    SELECT 1 FROM "Equipment"
                    WHERE cpms_normalize_employee_code("EquipmentCode") =
                          cpms_normalize_employee_code(NEW."EquipmentCode")
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Mã thiết bị bị trùng sau chuẩn hóa.');
                END;
                CREATE TRIGGER "TR_Equipment_NormalizedCode_Update"
                BEFORE UPDATE OF "EquipmentCode" ON "Equipment"
                WHEN EXISTS (
                    SELECT 1 FROM "Equipment"
                    WHERE "Id" != OLD."Id" AND cpms_normalize_employee_code("EquipmentCode") =
                          cpms_normalize_employee_code(NEW."EquipmentCode")
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Mã thiết bị bị trùng sau chuẩn hóa.');
                END;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_AssignedToId",
                table: "EquipmentAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_HandedOverById",
                table: "EquipmentAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_ReturnedById",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_AssignedToId",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_EquipmentId",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_ProjectId",
                table: "EquipmentAssignments");

            migrationBuilder.RenameColumn(
                name: "ReturnedById",
                table: "EquipmentAssignments",
                newName: "ReturnedByUserId");

            migrationBuilder.RenameColumn(
                name: "Notes",
                table: "EquipmentAssignments",
                newName: "HandoverNotes");

            migrationBuilder.RenameColumn(
                name: "HandedOverById",
                table: "EquipmentAssignments",
                newName: "HandedOverByUserId");

            migrationBuilder.RenameColumn(
                name: "AssignedToId",
                table: "EquipmentAssignments",
                newName: "AssignedToUserId");

            migrationBuilder.RenameIndex(
                name: "IX_EquipmentAssignments_ReturnedById",
                table: "EquipmentAssignments",
                newName: "IX_EquipmentAssignments_ReturnedByUserId");

            migrationBuilder.RenameIndex(
                name: "IX_EquipmentAssignments_HandedOverById",
                table: "EquipmentAssignments",
                newName: "IX_EquipmentAssignments_HandedOverByUserId");

            migrationBuilder.AlterColumn<string>(
                name: "HandedOverByUserId",
                table: "EquipmentAssignments",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AddColumn<int>(
                name: "HandoverCondition",
                table: "EquipmentAssignments",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReturnCondition",
                table: "EquipmentAssignments",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnNotes",
                table: "EquipmentAssignments",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BrandModel",
                table: "Equipment",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConcurrencyStamp",
                table: "Equipment",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Equipment",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PurchaseDate",
                table: "Equipment",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SerialNumber",
                table: "Equipment",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Equipment",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EquipmentId",
                table: "ConstructionLogs",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EquipmentAuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EquipmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    OldValue = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    NewValue = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    ActorUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ActorRole = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReasonOrNotes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentAuditLogs_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentAuditLogs_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentMaintenanceLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EquipmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    MaintenanceType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PerformedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Cost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    VendorOrAssignee = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentMaintenanceLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentMaintenanceLogs_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentMaintenanceLogs_Equipment_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentMaintenanceLogs_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_AssignedToUserId_ReturnedAt",
                table: "EquipmentAssignments",
                columns: new[] { "AssignedToUserId", "ReturnedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_EquipmentId",
                table: "EquipmentAssignments",
                column: "EquipmentId",
                unique: true,
                filter: "\"ReturnedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_EquipmentId_ReturnedAt",
                table: "EquipmentAssignments",
                columns: new[] { "EquipmentId", "ReturnedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_ProjectId_ReturnedAt",
                table: "EquipmentAssignments",
                columns: new[] { "ProjectId", "ReturnedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Status_IsActive",
                table: "Equipment",
                columns: new[] { "Status", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionLogs_EquipmentId",
                table: "ConstructionLogs",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAuditLogs_ActorUserId",
                table: "EquipmentAuditLogs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAuditLogs_EquipmentId_OccurredAt",
                table: "EquipmentAuditLogs",
                columns: new[] { "EquipmentId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_CreatedByUserId",
                table: "EquipmentMaintenanceLogs",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_EquipmentId_PerformedAt",
                table: "EquipmentMaintenanceLogs",
                columns: new[] { "EquipmentId", "PerformedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_ProjectId",
                table: "EquipmentMaintenanceLogs",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionLogs_Equipment_EquipmentId",
                table: "ConstructionLogs",
                column: "EquipmentId",
                principalTable: "Equipment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_AssignedToUserId",
                table: "EquipmentAssignments",
                column: "AssignedToUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_HandedOverByUserId",
                table: "EquipmentAssignments",
                column: "HandedOverByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_ReturnedByUserId",
                table: "EquipmentAssignments",
                column: "ReturnedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_Equipment_NormalizedCode_Insert";
                DROP TRIGGER "TR_Equipment_NormalizedCode_Update";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionLogs_Equipment_EquipmentId",
                table: "ConstructionLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_AssignedToUserId",
                table: "EquipmentAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_HandedOverByUserId",
                table: "EquipmentAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_ReturnedByUserId",
                table: "EquipmentAssignments");

            migrationBuilder.DropTable(
                name: "EquipmentAuditLogs");

            migrationBuilder.DropTable(
                name: "EquipmentMaintenanceLogs");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_AssignedToUserId_ReturnedAt",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_EquipmentId",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_EquipmentId_ReturnedAt",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_EquipmentAssignments_ProjectId_ReturnedAt",
                table: "EquipmentAssignments");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_Status_IsActive",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionLogs_EquipmentId",
                table: "ConstructionLogs");

            migrationBuilder.DropColumn(
                name: "HandoverCondition",
                table: "EquipmentAssignments");

            migrationBuilder.DropColumn(
                name: "ReturnCondition",
                table: "EquipmentAssignments");

            migrationBuilder.DropColumn(
                name: "ReturnNotes",
                table: "EquipmentAssignments");

            migrationBuilder.DropColumn(
                name: "BrandModel",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "PurchaseDate",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "SerialNumber",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "EquipmentId",
                table: "ConstructionLogs");

            migrationBuilder.RenameColumn(
                name: "ReturnedByUserId",
                table: "EquipmentAssignments",
                newName: "ReturnedById");

            migrationBuilder.RenameColumn(
                name: "HandoverNotes",
                table: "EquipmentAssignments",
                newName: "Notes");

            migrationBuilder.RenameColumn(
                name: "HandedOverByUserId",
                table: "EquipmentAssignments",
                newName: "HandedOverById");

            migrationBuilder.RenameColumn(
                name: "AssignedToUserId",
                table: "EquipmentAssignments",
                newName: "AssignedToId");

            migrationBuilder.RenameIndex(
                name: "IX_EquipmentAssignments_ReturnedByUserId",
                table: "EquipmentAssignments",
                newName: "IX_EquipmentAssignments_ReturnedById");

            migrationBuilder.RenameIndex(
                name: "IX_EquipmentAssignments_HandedOverByUserId",
                table: "EquipmentAssignments",
                newName: "IX_EquipmentAssignments_HandedOverById");

            migrationBuilder.AlterColumn<string>(
                name: "HandedOverById",
                table: "EquipmentAssignments",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_AssignedToId",
                table: "EquipmentAssignments",
                column: "AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_EquipmentId",
                table: "EquipmentAssignments",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_ProjectId",
                table: "EquipmentAssignments",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_AssignedToId",
                table: "EquipmentAssignments",
                column: "AssignedToId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_HandedOverById",
                table: "EquipmentAssignments",
                column: "HandedOverById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentAssignments_AspNetUsers_ReturnedById",
                table: "EquipmentAssignments",
                column: "ReturnedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
