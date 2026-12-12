using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class SeedJournalApprovalPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[,]
                {
                    { new Guid("01a26899-de31-742e-b9f4-60fe10421f16"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Follow the journals you submitted for approval.", 22, "Outbox", true, false, "accounting-my-journals", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "core", "transactions.create", new Guid("0194f700-0000-7000-8000-000000000001"), "My Submitted Journals", null, null, "/accounting/journals/mine" },
                    { new Guid("01a26899-de32-7500-88fe-9cfa74abad79"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve or reject journals entered by others.", 24, "Approval", true, false, "accounting-journal-approvals", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "core", "transactions.approve", new Guid("0194f700-0000-7000-8000-000000000001"), "Journal Approvals", null, null, "/accounting/journals/pending" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de31-742e-b9f4-60fe10421f16"));

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de32-7500-88fe-9cfa74abad79"));
        }
    }
}
