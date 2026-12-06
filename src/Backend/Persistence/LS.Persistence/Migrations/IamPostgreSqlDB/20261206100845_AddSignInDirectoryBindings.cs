using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddSignInDirectoryBindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SignInBindingRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    TicketHash = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    RequestedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignInBindingRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkspaceSignInBindings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    DirectoryKey = table.Column<string>(type: "character varying(253)", unicode: false, maxLength: 253, nullable: false),
                    DirectoryLabel = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    BoundByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    BoundAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReleaseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkspaceSignInBindings", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a05"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Release a workspace's sign-in directory binding to settle a dispute.", true, false, "release_sign_in_binding", "Release Sign-In Binding", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "PermissionResources",
                columns: new[] { "Id", "ContextKey", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a04"), "IAM", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Microsoft directories and Google domains bound for sign-in.", true, false, "sign_in", "Sign-in directories", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "Resource", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01"), "view", "IAM", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "View the Microsoft directories and Google domains bound for sign-in.", true, false, "sign_in.view", "sign_in", new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02"), "manage", "IAM", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Connect and remove Microsoft directories and Google domains for sign-in.", true, false, "sign_in.manage", "sign_in", new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a03"), "release_sign_in_binding", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Platform operation: release a workspace's sign-in directory binding.", true, false, "control_plane.release_sign_in_binding", "control_plane", new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SignInBindingRequests_ExpiresAt",
                table: "SignInBindingRequests",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_SignInBindingRequests_TenantId_TicketHash",
                table: "SignInBindingRequests",
                columns: new[] { "TenantId", "TicketHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceSignInBindings_Provider_DirectoryKey",
                table: "WorkspaceSignInBindings",
                columns: new[] { "Provider", "DirectoryKey" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceSignInBindings_TenantId",
                table: "WorkspaceSignInBindings",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignInBindingRequests");

            migrationBuilder.DropTable(
                name: "WorkspaceSignInBindings");

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a05"));

            migrationBuilder.DeleteData(
                table: "PermissionResources",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a04"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a03"));
        }
    }
}
