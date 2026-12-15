using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructionProjectManagement.Migrations
{
    /// <inheritdoc />
    public partial class MaterialCategoryCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MaterialCategories",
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
                    table.PrimaryKey("PK_MaterialCategories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialCategories_NormalizedName",
                table: "MaterialCategories",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__MaterialCategoryPreflight" (
                    "Error" TEXT CHECK ("Error" = '')
                );
                INSERT INTO "__MaterialCategoryPreflight"
                SELECT 'Material category exceeds 100 characters'
                WHERE EXISTS (SELECT 1 FROM "Materials" WHERE "Category" IS NOT NULL
                    AND length(cpms_clean_material_category("Category")) > 100);
                DROP TABLE "__MaterialCategoryPreflight";
                INSERT INTO "MaterialCategories" ("Name", "NormalizedName", "IsActive", "ConcurrencyStamp")
                SELECT "Name", cpms_normalize_material_category("Name"), 1, lower(hex(randomblob(16)))
                FROM (
                    SELECT 'Thép & cốt liệu' AS "Name"
                    UNION ALL SELECT 'Xi măng, vữa & phụ gia bê tông'
                    UNION ALL SELECT 'Vật tư xây & hoàn thiện'
                    UNION ALL SELECT 'Vật tư cơ điện (M&E)'
                    UNION ALL SELECT 'Vật tư cốp pha, giàn giáo & chống đỡ'
                    UNION ALL SELECT 'Vật tư phụ & tiêu hao'
                    UNION ALL SELECT 'Vật tư bảo hộ lao động (BHLĐ) & an toàn'
                    UNION ALL SELECT 'Nhiên liệu, dầu mỡ & hóa chất kỹ thuật'
                );
                INSERT OR IGNORE INTO "MaterialCategories" ("Name", "NormalizedName", "IsActive", "ConcurrencyStamp")
                SELECT cpms_clean_material_category("Category"), cpms_normalize_material_category("Category"),
                    1, lower(hex(randomblob(16)))
                FROM "Materials"
                WHERE "Category" IS NOT NULL AND length(cpms_clean_material_category("Category")) > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaterialCategories");
        }
    }
}
