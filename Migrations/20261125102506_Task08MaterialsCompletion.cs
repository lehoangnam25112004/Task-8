using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task08MaterialsCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__Task08Preflight" (
                    "Error" TEXT CONSTRAINT "TASK08_InvalidOrDuplicateData_ResolveBeforeMigration" CHECK ("Error" = '')
                );
                INSERT INTO "__Task08Preflight" SELECT 'DuplicateCode' WHERE EXISTS (
                    SELECT 1 FROM "Materials" GROUP BY cpms_normalize_employee_code("MaterialCode") HAVING COUNT(*) > 1);
                INSERT INTO "__Task08Preflight" SELECT 'DuplicateName' WHERE EXISTS (
                    SELECT 1 FROM "Materials" GROUP BY cpms_normalize_name("Name") HAVING COUNT(*) > 1);
                INSERT INTO "__Task08Preflight" SELECT 'InvalidMaterial' WHERE EXISTS (
                    SELECT 1 FROM "Materials" WHERE length(trim("MaterialCode")) NOT BETWEEN 1 AND 50
                    OR length(trim("Name")) NOT BETWEEN 1 AND 200 OR length(trim("Unit")) NOT BETWEEN 1 AND 30
                    OR cpms_valid_material_quantity("CurrentStock") = 0);
                INSERT INTO "__Task08Preflight" SELECT 'InvalidRequest' WHERE EXISTS (
                    SELECT 1 FROM "MaterialRequests" r LEFT JOIN "Tasks" t ON r."TaskId" = t."Id"
                    WHERE length(r."Notes") > 500 OR (r."TaskId" IS NOT NULL AND (t."Id" IS NULL OR t."ProjectId" != r."ProjectId")));
                INSERT INTO "__Task08Preflight" SELECT 'InvalidQuantity' WHERE EXISTS (
                    SELECT 1 FROM "MaterialRequestItems" WHERE cpms_valid_material_quantity("QuantityRequested") = 0
                    OR CAST("QuantityRequested" AS REAL) <= 0 OR cpms_valid_material_quantity("QuantityIssued") = 0
                    OR cpms_compare_material_quantities("QuantityIssued", "QuantityRequested") > 0);
                DROP TABLE "__Task08Preflight";
                """);
            migrationBuilder.AddColumn<decimal>(
                name: "QuantityAfter",
                table: "MaterialTransactions",
                type: "TEXT",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QuantityBefore",
                table: "MaterialTransactions",
                type: "TEXT",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                table: "Materials",
                type: "TEXT",
                maxLength: 36,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Materials",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Materials",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Materials",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                table: "MaterialRequests",
                type: "TEXT",
                maxLength: 36,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DocumentReference",
                table: "MaterialRequests",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HandoverNote",
                table: "MaterialRequests",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "IssuedAt",
                table: "MaterialRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IssuedById",
                table: "MaterialRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiverName",
                table: "MaterialRequests",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAt",
                table: "MaterialRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectedById",
                table: "MaterialRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "MaterialRequests",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MaterialAuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PerformedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    PerformedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Detail = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialAuditLogs_AspNetUsers_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialAuditLogs_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Legacy timestamps mark the upgrade, not the original creation date.
            migrationBuilder.Sql("""
                UPDATE "Materials" SET "MaterialCode" = cpms_normalize_employee_code("MaterialCode"),
                    "NormalizedName" = cpms_normalize_name("Name"), "CreatedAt" = CURRENT_TIMESTAMP,
                    "ConcurrencyStamp" = lower(hex(randomblob(16)));
                UPDATE "MaterialRequests" SET "ConcurrencyStamp" = lower(hex(randomblob(16)));
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Materials_NormalizedName",
                table: "Materials",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Materials_Stock",
                table: "Materials",
                sql: "CAST(\"CurrentStock\" AS REAL) >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequests_IssuedById",
                table: "MaterialRequests",
                column: "IssuedById");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequests_RejectedById",
                table: "MaterialRequests",
                column: "RejectedById");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MaterialRequestItems_Quantity",
                table: "MaterialRequestItems",
                sql: "CAST(\"QuantityRequested\" AS REAL) > 0 AND CAST(\"QuantityIssued\" AS REAL) >= 0 AND cpms_compare_material_quantities(\"QuantityIssued\", \"QuantityRequested\") <= 0");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialAuditLogs_PerformedByUserId",
                table: "MaterialAuditLogs",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialAuditLogs_ProjectId",
                table: "MaterialAuditLogs",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_MaterialRequests_AspNetUsers_IssuedById",
                table: "MaterialRequests",
                column: "IssuedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MaterialRequests_AspNetUsers_RejectedById",
                table: "MaterialRequests",
                column: "RejectedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_MaterialTransactions_NewBalances" BEFORE INSERT ON "MaterialTransactions"
                WHEN NEW."QuantityBefore" IS NULL OR NEW."QuantityAfter" IS NULL
                    OR CAST(NEW."QuantityBefore" AS REAL) < 0 OR CAST(NEW."QuantityAfter" AS REAL) < 0
                BEGIN SELECT RAISE(ABORT, 'New material transactions require nonnegative before/after balances'); END;
                CREATE TRIGGER "TR_MaterialTransactions_Immutable_Update" BEFORE UPDATE ON "MaterialTransactions"
                BEGIN SELECT RAISE(ABORT, 'Material transaction history is immutable'); END;
                CREATE TRIGGER "TR_MaterialTransactions_Immutable_Delete" BEFORE DELETE ON "MaterialTransactions"
                BEGIN SELECT RAISE(ABORT, 'Material transaction history is immutable'); END;
                CREATE TRIGGER "TR_MaterialAuditLogs_Immutable_Update" BEFORE UPDATE ON "MaterialAuditLogs"
                BEGIN SELECT RAISE(ABORT, 'Material audit history is immutable'); END;
                CREATE TRIGGER "TR_MaterialAuditLogs_Immutable_Delete" BEFORE DELETE ON "MaterialAuditLogs"
                BEGIN SELECT RAISE(ABORT, 'Material audit history is immutable'); END;
                CREATE TRIGGER "TR_MaterialRequests_NoHistoricalDelete" BEFORE DELETE ON "MaterialRequests"
                WHEN OLD."Status" IN (1, 3)
                BEGIN SELECT RAISE(ABORT, 'Approved and issued material requests cannot be deleted'); END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_MaterialTransactions_NewBalances";
                DROP TRIGGER IF EXISTS "TR_MaterialTransactions_Immutable_Update";
                DROP TRIGGER IF EXISTS "TR_MaterialTransactions_Immutable_Delete";
                DROP TRIGGER IF EXISTS "TR_MaterialAuditLogs_Immutable_Update";
                DROP TRIGGER IF EXISTS "TR_MaterialAuditLogs_Immutable_Delete";
                DROP TRIGGER IF EXISTS "TR_MaterialRequests_NoHistoricalDelete";
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_MaterialRequests_AspNetUsers_IssuedById",
                table: "MaterialRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_MaterialRequests_AspNetUsers_RejectedById",
                table: "MaterialRequests");

            migrationBuilder.DropTable(
                name: "MaterialAuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_Materials_NormalizedName",
                table: "Materials");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Materials_Stock",
                table: "Materials");

            migrationBuilder.DropIndex(
                name: "IX_MaterialRequests_IssuedById",
                table: "MaterialRequests");

            migrationBuilder.DropIndex(
                name: "IX_MaterialRequests_RejectedById",
                table: "MaterialRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MaterialRequestItems_Quantity",
                table: "MaterialRequestItems");

            migrationBuilder.DropColumn(
                name: "QuantityAfter",
                table: "MaterialTransactions");

            migrationBuilder.DropColumn(
                name: "QuantityBefore",
                table: "MaterialTransactions");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "DocumentReference",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "HandoverNote",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "IssuedAt",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "IssuedById",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "ReceiverName",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "RejectedAt",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "RejectedById",
                table: "MaterialRequests");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "MaterialRequests");
        }
    }
}
