using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.CheckOffPostgreSqlDB
{
    /// <inheritdoc />
    public partial class MakeCheckoffPostable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MemberEmployments_TenantId_EmployerId_EmployeePayrollNumber",
                schema: "checkoff",
                table: "MemberEmployments");

            migrationBuilder.AddColumn<bool>(
                name: "IsTotalOnly",
                schema: "checkoff",
                table: "CheckoffStagingRows",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PostedAmount",
                schema: "checkoff",
                table: "CheckoffStagingRows",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<Guid>(
                name: "LoanId",
                schema: "checkoff",
                table: "CheckoffStagingLoanAllocations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "LoanNumber",
                schema: "checkoff",
                table: "CheckoffStagingLoanAllocations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExpectedLoanAmount",
                schema: "checkoff",
                table: "CheckoffInstructions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LoanNumber",
                schema: "checkoff",
                table: "CheckoffInstructions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PostedAt",
                schema: "checkoff",
                table: "CheckoffBatches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostedBy",
                schema: "checkoff",
                table: "CheckoffBatches",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PostingStartedAt",
                schema: "checkoff",
                table: "CheckoffBatches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValidatedBy",
                schema: "checkoff",
                table: "CheckoffBatches",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EmployerPayments",
                schema: "checkoff",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployerPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployerPayments_Employers_EmployerId",
                        column: x => x.EmployerId,
                        principalSchema: "checkoff",
                        principalTable: "Employers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberEmployments_TenantId_EmployerId_EmployeePayrollNumber",
                schema: "checkoff",
                table: "MemberEmployments",
                columns: new[] { "TenantId", "EmployerId", "EmployeePayrollNumber" },
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffInstructions_TenantId_MemberEmploymentId",
                schema: "checkoff",
                table: "CheckoffInstructions",
                columns: new[] { "TenantId", "MemberEmploymentId" },
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffBatches_TenantId_EmployerId_BatchReference",
                schema: "checkoff",
                table: "CheckoffBatches",
                columns: new[] { "TenantId", "EmployerId", "BatchReference" },
                unique: true,
                filter: "\"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_EmployerPayments_EmployerId",
                schema: "checkoff",
                table: "EmployerPayments",
                column: "EmployerId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployerPayments_TenantId_EmployerId_Reference",
                schema: "checkoff",
                table: "EmployerPayments",
                columns: new[] { "TenantId", "EmployerId", "Reference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployerPayments",
                schema: "checkoff");

            migrationBuilder.DropIndex(
                name: "IX_MemberEmployments_TenantId_EmployerId_EmployeePayrollNumber",
                schema: "checkoff",
                table: "MemberEmployments");

            migrationBuilder.DropIndex(
                name: "IX_CheckoffInstructions_TenantId_MemberEmploymentId",
                schema: "checkoff",
                table: "CheckoffInstructions");

            migrationBuilder.DropIndex(
                name: "IX_CheckoffBatches_TenantId_EmployerId_BatchReference",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.DropColumn(
                name: "IsTotalOnly",
                schema: "checkoff",
                table: "CheckoffStagingRows");

            migrationBuilder.DropColumn(
                name: "PostedAmount",
                schema: "checkoff",
                table: "CheckoffStagingRows");

            migrationBuilder.DropColumn(
                name: "LoanNumber",
                schema: "checkoff",
                table: "CheckoffStagingLoanAllocations");

            migrationBuilder.DropColumn(
                name: "ExpectedLoanAmount",
                schema: "checkoff",
                table: "CheckoffInstructions");

            migrationBuilder.DropColumn(
                name: "LoanNumber",
                schema: "checkoff",
                table: "CheckoffInstructions");

            migrationBuilder.DropColumn(
                name: "PostedAt",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.DropColumn(
                name: "PostedBy",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.DropColumn(
                name: "PostingStartedAt",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.DropColumn(
                name: "ValidatedBy",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.AlterColumn<Guid>(
                name: "LoanId",
                schema: "checkoff",
                table: "CheckoffStagingLoanAllocations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MemberEmployments_TenantId_EmployerId_EmployeePayrollNumber",
                schema: "checkoff",
                table: "MemberEmployments",
                columns: new[] { "TenantId", "EmployerId", "EmployeePayrollNumber" },
                unique: true);
        }
    }
}
