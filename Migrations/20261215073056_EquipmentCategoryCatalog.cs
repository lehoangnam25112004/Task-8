using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class EquipmentCategoryCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquipmentCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentCategories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentCategories_NormalizedName",
                table: "EquipmentCategories",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.Sql("""
                INSERT INTO "EquipmentCategories" ("Name", "NormalizedName", "IsActive", "ConcurrencyStamp")
                SELECT "Name", cpms_normalize_material_category("Name"), 1, lower(hex(randomblob(16)))
                FROM (
                    SELECT 'Máy thi công nặng' AS "Name"
                    UNION ALL SELECT 'Máy trộn & bê tông'
                    UNION ALL SELECT 'Thiết bị đo đạc & kiểm định'
                    UNION ALL SELECT 'Dụng cụ cầm tay & điện'
                    UNION ALL SELECT 'Giàn giáo & cốp pha'
                    UNION ALL SELECT 'Thiết bị an toàn & hỗ trợ công trường'
                );
                INSERT OR IGNORE INTO "EquipmentCategories" ("Name", "NormalizedName", "IsActive", "ConcurrencyStamp")
                SELECT cpms_clean_material_category("Category"), cpms_normalize_material_category("Category"),
                    1, lower(hex(randomblob(16)))
                FROM "Equipment"
                WHERE "Category" IS NOT NULL AND length(cpms_clean_material_category("Category")) > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentCategories");
        }
    }
}
