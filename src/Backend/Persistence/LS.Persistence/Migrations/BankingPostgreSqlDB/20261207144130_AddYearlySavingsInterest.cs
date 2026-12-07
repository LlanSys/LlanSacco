using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddYearlySavingsInterest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastInterestAccruedOn",
                schema: "banking",
                table: "SavingsAccounts");

            migrationBuilder.CreateTable(
                name: "SavingsInterestAccruals",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SavingsProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccruedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ClosingBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsInterestAccruals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavingsInterestAccruals_SavingsProducts_SavingsProductId",
                        column: x => x.SavingsProductId,
                        principalSchema: "banking",
                        principalTable: "SavingsProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SavingsInterestRuns",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SavingsProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    WithholdingTaxRate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AccountCount = table.Column<int>(type: "integer", nullable: false),
                    TotalInterest = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TotalTax = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PreparedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ApprovedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ApprovalReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsInterestRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavingsInterestRuns_SavingsProducts_SavingsProductId",
                        column: x => x.SavingsProductId,
                        principalSchema: "banking",
                        principalTable: "SavingsProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SavingsInterestAllocations",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SavingsInterestRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavingsAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    AverageBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Interest = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    WithholdingTax = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsInterestAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavingsInterestAllocations_SavingsAccounts_SavingsAccountId",
                        column: x => x.SavingsAccountId,
                        principalSchema: "banking",
                        principalTable: "SavingsAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SavingsInterestAllocations_SavingsInterestRuns_SavingsInter~",
                        column: x => x.SavingsInterestRunId,
                        principalSchema: "banking",
                        principalTable: "SavingsInterestRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestAccruals_SavingsProductId",
                schema: "banking",
                table: "SavingsInterestAccruals",
                column: "SavingsProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestAccruals_TenantId_SavingsProductId_AccruedOn",
                schema: "banking",
                table: "SavingsInterestAccruals",
                columns: new[] { "TenantId", "SavingsProductId", "AccruedOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestAllocations_SavingsAccountId",
                schema: "banking",
                table: "SavingsInterestAllocations",
                column: "SavingsAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestAllocations_SavingsInterestRunId_SavingsAcco~",
                schema: "banking",
                table: "SavingsInterestAllocations",
                columns: new[] { "SavingsInterestRunId", "SavingsAccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestRuns_SavingsProductId",
                schema: "banking",
                table: "SavingsInterestRuns",
                column: "SavingsProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsInterestRuns_TenantId_SavingsProductId_Year",
                schema: "banking",
                table: "SavingsInterestRuns",
                columns: new[] { "TenantId", "SavingsProductId", "Year" },
                unique: true,
                filter: "\"Status\" <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavingsInterestAccruals",
                schema: "banking");

            migrationBuilder.DropTable(
                name: "SavingsInterestAllocations",
                schema: "banking");

            migrationBuilder.DropTable(
                name: "SavingsInterestRuns",
                schema: "banking");

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastInterestAccruedOn",
                schema: "banking",
                table: "SavingsAccounts",
                type: "date",
                nullable: true);
        }
    }
}
