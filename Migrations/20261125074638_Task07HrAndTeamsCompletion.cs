using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class Task07HrAndTeamsCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__Task07Preflight" (
                    "Error" TEXT CONSTRAINT "TASK07_DuplicateNormalizedNames_ResolveBeforeMigration" CHECK ("Error" = '')
                );
                INSERT INTO "__Task07Preflight" ("Error")
                SELECT 'Department'
                WHERE EXISTS (SELECT 1 FROM "Departments"
                    GROUP BY cpms_normalize_name("Name") HAVING COUNT(*) > 1);
                INSERT INTO "__Task07Preflight" ("Error")
                SELECT 'ConstructionTeam'
                WHERE EXISTS (SELECT 1 FROM "ConstructionTeams"
                    GROUP BY cpms_normalize_name("Name") HAVING COUNT(*) > 1);
                INSERT INTO "__Task07Preflight" ("Error")
                SELECT 'EmployeeCode'
                WHERE EXISTS (SELECT 1 FROM "Employees"
                    GROUP BY cpms_normalize_employee_code("EmployeeCode") HAVING COUNT(*) > 1);
                DROP TABLE "__Task07Preflight";
                """);
            migrationBuilder.DropIndex(
                name: "IX_TeamMembers_TeamId_EmployeeId",
                table: "TeamMembers");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "TeamMembers",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "JoinedAt",
                table: "TeamMembers",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1));

            migrationBuilder.AddColumn<DateTime>(
                name: "LeftAt",
                table: "TeamMembers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoleInTeam",
                table: "TeamMembers",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Employees",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedByUserId",
                table: "Employees",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Departments",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Departments",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Departments",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ConstructionTeams",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1));

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "ConstructionTeams",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "LeaderId",
                table: "ConstructionTeams",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "ConstructionTeams",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "ConstructionTeams",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HrAuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PerformedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    PerformedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Detail = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HrAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HrAuditLogs_AspNetUsers_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                UPDATE "Departments" SET "NormalizedName" = cpms_normalize_name("Name");
                UPDATE "ConstructionTeams" SET "NormalizedName" = cpms_normalize_name("Name");
                UPDATE "ConstructionTeams" SET "CreatedAt" = CURRENT_TIMESTAMP;
                UPDATE "TeamMembers" SET "JoinedAt" = CURRENT_TIMESTAMP;
                UPDATE "Employees" SET "EmployeeCode" = cpms_normalize_employee_code("EmployeeCode");
                UPDATE "TeamMembers"
                SET "IsActive" = 0, "LeftAt" = "JoinedAt"
                WHERE EXISTS (SELECT 1 FROM "Employees"
                    WHERE "Employees"."Id" = "TeamMembers"."EmployeeId" AND "Employees"."IsActive" = 0);
                INSERT INTO "Departments" ("Name", "NormalizedName", "IsActive")
                SELECT "Name", cpms_normalize_name("Name"), 1
                FROM (
                    SELECT 'Ban Giám đốc' AS "Name"
                    UNION ALL SELECT 'Phòng Kỹ thuật - Thi công'
                    UNION ALL SELECT 'Phòng Quản lý Dự án'
                    UNION ALL SELECT 'Phòng Vật tư - Thiết bị'
                    UNION ALL SELECT 'Phòng Kế hoạch - Đấu thầu'
                    UNION ALL SELECT 'Phòng Hành chính - Nhân sự'
                )
                WHERE NOT EXISTS (SELECT 1 FROM "Departments");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_TeamMembers_TeamId_EmployeeId",
                table: "TeamMembers",
                columns: new[] { "TeamId", "EmployeeId" },
                unique: true,
                filter: "\"IsActive\" = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TeamMembers_Lifecycle",
                table: "TeamMembers",
                sql: "(\"IsActive\" = 1 AND \"LeftAt\" IS NULL) OR (\"IsActive\" = 0 AND \"LeftAt\" IS NOT NULL AND \"LeftAt\" >= \"JoinedAt\")");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_Name",
                table: "Departments",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionTeams_LeaderId",
                table: "ConstructionTeams",
                column: "LeaderId");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionTeams_NormalizedName",
                table: "ConstructionTeams",
                column: "NormalizedName",
                unique: true,
                filter: "\"ProjectId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ConstructionTeams_ProjectId_NormalizedName",
                table: "ConstructionTeams",
                columns: new[] { "ProjectId", "NormalizedName" },
                unique: true,
                filter: "\"ProjectId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_HrAuditLogs_EntityType_EntityId_PerformedAt",
                table: "HrAuditLogs",
                columns: new[] { "EntityType", "EntityId", "PerformedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HrAuditLogs_PerformedByUserId",
                table: "HrAuditLogs",
                column: "PerformedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionTeams_Employees_LeaderId",
                table: "ConstructionTeams",
                column: "LeaderId",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ConstructionTeams_Projects_ProjectId",
                table: "ConstructionTeams",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionTeams_Employees_LeaderId",
                table: "ConstructionTeams");

            migrationBuilder.DropForeignKey(
                name: "FK_ConstructionTeams_Projects_ProjectId",
                table: "ConstructionTeams");

            migrationBuilder.DropTable(
                name: "HrAuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_TeamMembers_TeamId_EmployeeId",
                table: "TeamMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TeamMembers_Lifecycle",
                table: "TeamMembers");

            migrationBuilder.DropIndex(
                name: "IX_Departments_Name",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionTeams_LeaderId",
                table: "ConstructionTeams");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionTeams_NormalizedName",
                table: "ConstructionTeams");

            migrationBuilder.DropIndex(
                name: "IX_ConstructionTeams_ProjectId_NormalizedName",
                table: "ConstructionTeams");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "TeamMembers");

            migrationBuilder.DropColumn(
                name: "JoinedAt",
                table: "TeamMembers");

            migrationBuilder.DropColumn(
                name: "LeftAt",
                table: "TeamMembers");

            migrationBuilder.DropColumn(
                name: "RoleInTeam",
                table: "TeamMembers");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "UpdatedByUserId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ConstructionTeams");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "ConstructionTeams");

            migrationBuilder.DropColumn(
                name: "LeaderId",
                table: "ConstructionTeams");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "ConstructionTeams");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "ConstructionTeams");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMembers_TeamId_EmployeeId",
                table: "TeamMembers",
                columns: new[] { "TeamId", "EmployeeId" },
                unique: true);
        }
    }
}
