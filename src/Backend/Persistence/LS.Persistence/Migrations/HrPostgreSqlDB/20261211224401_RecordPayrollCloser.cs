using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.HrPostgreSqlDB
{
    /// <inheritdoc />
    public partial class RecordPayrollCloser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAt",
                table: "Hr_PayrollPeriods",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedBy",
                table: "Hr_PayrollPeriods",
                type: "text",
                nullable: true);

            // Until now closing overwrote the run's actor and time, so a closed period's "processed" values are its
            // closer's. Copy them to the closing columns; the original run's actor cannot be recovered.
            migrationBuilder.Sql("""
                UPDATE "Hr_PayrollPeriods"
                SET "ClosedAt" = "ProcessedAt", "ClosedBy" = "ProcessedBy"
                WHERE "Status" = 'Closed' AND "ClosedAt" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "Hr_PayrollPeriods");

            migrationBuilder.DropColumn(
                name: "ClosedBy",
                table: "Hr_PayrollPeriods");
        }
    }
}
