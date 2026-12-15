using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class NormalizeModuleKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Module keys have one stored form, trimmed and lowercase (ModuleKeys.Normalize). Rows written before that rule
            // may differ only in case, which PostgreSQL treats as different keys: keep one row per tenant and key (the
            // active one, then the one already normalized) and normalize the rest. The seed rows are updated below.
            migrationBuilder.Sql("""
                DELETE FROM "TenantModules" WHERE "Id" IN (
                    SELECT "Id" FROM (
                        SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "TenantId", lower(btrim("ModuleKey"))
                            ORDER BY "IsActive" DESC, ("ModuleKey" = lower(btrim("ModuleKey"))) DESC, "Id") AS "Rank"
                        FROM "TenantModules") AS "Ranked"
                    WHERE "Rank" > 1);
                UPDATE "TenantModules" SET "ModuleKey" = lower(btrim("ModuleKey")) WHERE "ModuleKey" <> lower(btrim("ModuleKey"));
                """);

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000002"),
                column: "ModuleKey",
                value: "core");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000003"),
                column: "ModuleKey",
                value: "iam");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000004"),
                column: "ModuleKey",
                value: "banking");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000005"),
                column: "ModuleKey",
                value: "hr");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000002"),
                column: "ModuleKey",
                value: "Core");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000003"),
                column: "ModuleKey",
                value: "IAM");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000004"),
                column: "ModuleKey",
                value: "Banking");

            migrationBuilder.UpdateData(
                table: "TenantModules",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000005"),
                column: "ModuleKey",
                value: "HR");
        }
    }
}
