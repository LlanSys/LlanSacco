using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.LoansPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ChargeLoanInterest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LoanRepaymentSchedules_LoanApplicationId",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "IsPaid",
                table: "LoanRepaymentSchedules");

            migrationBuilder.RenameColumn(
                name: "AmountPaid",
                table: "LoanRepaymentSchedules",
                newName: "PrincipalPaid");

            migrationBuilder.AddColumn<DateOnly>(
                name: "ChargedOn",
                table: "LoanRepaymentSchedules",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestCharged",
                table: "LoanRepaymentSchedules",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestPaid",
                table: "LoanRepaymentSchedules",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PrincipalDue",
                table: "LoanRepaymentSchedules",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "LoanRepaymentAllocations",
                schema: "loans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LoanRepaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoanRepaymentScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Interest = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Principal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoanRepaymentAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoanRepaymentAllocations_LoanRepaymentSchedules_LoanRepayme~",
                        column: x => x.LoanRepaymentScheduleId,
                        principalTable: "LoanRepaymentSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoanRepaymentAllocations_LoanRepayments_LoanRepaymentId",
                        column: x => x.LoanRepaymentId,
                        principalTable: "LoanRepayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepaymentSchedules_LoanApplicationId_InstallmentNumber",
                table: "LoanRepaymentSchedules",
                columns: new[] { "LoanApplicationId", "InstallmentNumber" },
                unique: true,
                filter: "\"CancelledAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepaymentAllocations_LoanRepaymentId",
                schema: "loans",
                table: "LoanRepaymentAllocations",
                column: "LoanRepaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepaymentAllocations_LoanRepaymentScheduleId",
                schema: "loans",
                table: "LoanRepaymentAllocations",
                column: "LoanRepaymentScheduleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoanRepaymentAllocations",
                schema: "loans");

            migrationBuilder.DropIndex(
                name: "IX_LoanRepaymentSchedules_LoanApplicationId_InstallmentNumber",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "ChargedOn",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "InterestCharged",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "InterestPaid",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "PrincipalDue",
                table: "LoanRepaymentSchedules");

            migrationBuilder.RenameColumn(
                name: "PrincipalPaid",
                table: "LoanRepaymentSchedules",
                newName: "AmountPaid");

            migrationBuilder.AddColumn<bool>(
                name: "IsPaid",
                table: "LoanRepaymentSchedules",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepaymentSchedules_LoanApplicationId",
                table: "LoanRepaymentSchedules",
                column: "LoanApplicationId");
        }
    }
}
