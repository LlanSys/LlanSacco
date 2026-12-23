using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.LoansPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddLoanReversals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LoanRepayments_TenantId_ReceiptNumber",
                table: "LoanRepayments");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "LoanRepaymentSchedules",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JournalReference",
                table: "LoanRepayments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                table: "LoanRepayments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PendingReversalId",
                table: "LoanApplications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReversedDisbursements",
                table: "LoanApplications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StatusBeforeClosing",
                table: "LoanApplications",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LoanReversals",
                schema: "loans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LoanId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TransactionAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PostedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Reason = table.Column<string>(type: "character varying(350)", maxLength: 350, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecidedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    GuaranteeShortfall = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoanReversals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepayments_TenantId_ReceiptNumber",
                table: "LoanRepayments",
                columns: new[] { "TenantId", "ReceiptNumber" },
                unique: true,
                filter: "\"ReversedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LoanReversals_TenantId_JournalReference",
                schema: "loans",
                table: "LoanReversals",
                columns: new[] { "TenantId", "JournalReference" },
                unique: true,
                filter: "\"Status\" IN ('Pending', 'WaitingForBanking', 'Approved')");

            migrationBuilder.CreateIndex(
                name: "IX_LoanReversals_TenantId_Status_CreatedAt",
                schema: "loans",
                table: "LoanReversals",
                columns: new[] { "TenantId", "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoanReversals",
                schema: "loans");

            migrationBuilder.DropIndex(
                name: "IX_LoanRepayments_TenantId_ReceiptNumber",
                table: "LoanRepayments");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "LoanRepaymentSchedules");

            migrationBuilder.DropColumn(
                name: "JournalReference",
                table: "LoanRepayments");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                table: "LoanRepayments");

            migrationBuilder.DropColumn(
                name: "PendingReversalId",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "ReversedDisbursements",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "StatusBeforeClosing",
                table: "LoanApplications");

            migrationBuilder.CreateIndex(
                name: "IX_LoanRepayments_TenantId_ReceiptNumber",
                table: "LoanRepayments",
                columns: new[] { "TenantId", "ReceiptNumber" },
                unique: true);
        }
    }
}
