using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class TrackProvisioningAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientOrigin",
                table: "Tenants",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProvisioningDeadline",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProvisioningOperationId",
                table: "Tenants",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Tenants",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-0000-7000-8000-000000000001"),
                columns: new[] { "ClientOrigin", "ProvisioningDeadline", "ProvisioningOperationId" },
                values: new object[] { null, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Status_ProvisioningDeadline",
                table: "Tenants",
                columns: new[] { "Status", "ProvisioningDeadline" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tenants_Status_ProvisioningDeadline",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ClientOrigin",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ProvisioningDeadline",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ProvisioningOperationId",
                table: "Tenants");
        }
    }
}
