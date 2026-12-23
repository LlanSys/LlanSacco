using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddBankingReversals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShareTransactions_TenantId_TransactionType_ReferenceNumber",
                table: "ShareTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SavingsTransactions_TenantId_Type_ExternalReferenceId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropIndex(
                name: "IX_FosaTransactions_TenantId_Reference",
                table: "FosaTransactions");

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfId",
                table: "ShareTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                table: "ShareTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentTransactionId",
                schema: "banking",
                table: "SavingsTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfId",
                schema: "banking",
                table: "SavingsTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                schema: "banking",
                table: "SavingsTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfId",
                table: "FosaTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                table: "FosaTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestForfeited",
                schema: "banking",
                table: "DepositTransactions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentTransactionId",
                schema: "banking",
                table: "DepositTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfId",
                schema: "banking",
                table: "DepositTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                schema: "banking",
                table: "DepositTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfId",
                table: "CashMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                table: "CashMovements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BankingReversals",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TransactionAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PostedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TellerTillId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(350)", maxLength: 350, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecidedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankingReversals", x => x.Id);
                });

            // Fees and penalties were saved with their withdrawal but never linked to it. A reversal returns both, so each is
            // linked to the closest withdrawal of its account, and the interest given up is read from the penalty's reference.
            migrationBuilder.Sql("""
                UPDATE banking."SavingsTransactions" child
                SET "ParentTransactionId" = (
                    SELECT parent."Id" FROM banking."SavingsTransactions" parent
                    WHERE parent."TenantId" = child."TenantId" AND parent."SavingsAccountId" = child."SavingsAccountId"
                      AND parent."Type" = 'Withdrawal'
                      AND parent."CreatedAt" BETWEEN child."CreatedAt" - INTERVAL '10 seconds' AND child."CreatedAt" + INTERVAL '10 seconds'
                    ORDER BY ABS(EXTRACT(EPOCH FROM parent."CreatedAt" - child."CreatedAt")), parent."Id"
                    LIMIT 1)
                WHERE child."Type" = 'Fee';

                UPDATE banking."DepositTransactions" child
                SET "ParentTransactionId" = (
                    SELECT parent."Id" FROM banking."DepositTransactions" parent
                    WHERE parent."TenantId" = child."TenantId" AND parent."DepositAccountId" = child."DepositAccountId"
                      AND parent."Type" = 'Withdrawal'
                      AND parent."CreatedAt" BETWEEN child."CreatedAt" - INTERVAL '10 seconds' AND child."CreatedAt" + INTERVAL '10 seconds'
                    ORDER BY ABS(EXTRACT(EPOCH FROM parent."CreatedAt" - child."CreatedAt")), parent."Id"
                    LIMIT 1)
                WHERE child."Type" = 'Penalty';

                UPDATE banking."DepositTransactions"
                SET "InterestForfeited" = SUBSTRING("Reference" FROM '^Early Withdrawal Interest Forfeiture: ([0-9]+([.][0-9]+)?)$')::numeric
                WHERE "Type" = 'Penalty' AND "Reference" ~ '^Early Withdrawal Interest Forfeiture: [0-9]+([.][0-9]+)?$';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ShareTransactions_TenantId_ReversalOfId",
                table: "ShareTransactions",
                columns: new[] { "TenantId", "ReversalOfId" },
                unique: true,
                filter: "\"ReversalOfId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ShareTransactions_TenantId_TransactionType_ReferenceNumber",
                table: "ShareTransactions",
                columns: new[] { "TenantId", "TransactionType", "ReferenceNumber" },
                unique: true,
                filter: "\"ReferenceNumber\" IS NOT NULL AND \"ReversedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsTransactions_ParentTransactionId",
                schema: "banking",
                table: "SavingsTransactions",
                column: "ParentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsTransactions_TenantId_ReversalOfId",
                schema: "banking",
                table: "SavingsTransactions",
                columns: new[] { "TenantId", "ReversalOfId" },
                unique: true,
                filter: "\"ReversalOfId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsTransactions_TenantId_Type_ExternalReferenceId",
                schema: "banking",
                table: "SavingsTransactions",
                columns: new[] { "TenantId", "Type", "ExternalReferenceId" },
                unique: true,
                filter: "\"ExternalReferenceId\" IS NOT NULL AND \"ReversedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FosaTransactions_TenantId_Reference",
                table: "FosaTransactions",
                columns: new[] { "TenantId", "Reference" },
                unique: true,
                filter: "\"ReversedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FosaTransactions_TenantId_ReversalOfId",
                table: "FosaTransactions",
                columns: new[] { "TenantId", "ReversalOfId" },
                unique: true,
                filter: "\"ReversalOfId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DepositTransactions_ParentTransactionId",
                schema: "banking",
                table: "DepositTransactions",
                column: "ParentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_DepositTransactions_TenantId_ReversalOfId",
                schema: "banking",
                table: "DepositTransactions",
                columns: new[] { "TenantId", "ReversalOfId" },
                unique: true,
                filter: "\"ReversalOfId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_TenantId_ReversalOfId",
                table: "CashMovements",
                columns: new[] { "TenantId", "ReversalOfId" },
                unique: true,
                filter: "\"ReversalOfId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankingReversals_TenantId_Status_CreatedAt",
                schema: "banking",
                table: "BankingReversals",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BankingReversals_TenantId_TransactionId",
                schema: "banking",
                table: "BankingReversals",
                columns: new[] { "TenantId", "TransactionId" },
                unique: true,
                filter: "\"Status\" IN ('Pending', 'Approved')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankingReversals",
                schema: "banking");

            migrationBuilder.DropIndex(
                name: "IX_ShareTransactions_TenantId_ReversalOfId",
                table: "ShareTransactions");

            migrationBuilder.DropIndex(
                name: "IX_ShareTransactions_TenantId_TransactionType_ReferenceNumber",
                table: "ShareTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SavingsTransactions_ParentTransactionId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SavingsTransactions_TenantId_ReversalOfId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SavingsTransactions_TenantId_Type_ExternalReferenceId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropIndex(
                name: "IX_FosaTransactions_TenantId_Reference",
                table: "FosaTransactions");

            migrationBuilder.DropIndex(
                name: "IX_FosaTransactions_TenantId_ReversalOfId",
                table: "FosaTransactions");

            migrationBuilder.DropIndex(
                name: "IX_DepositTransactions_ParentTransactionId",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropIndex(
                name: "IX_DepositTransactions_TenantId_ReversalOfId",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropIndex(
                name: "IX_CashMovements_TenantId_ReversalOfId",
                table: "CashMovements");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                table: "ShareTransactions");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                table: "ShareTransactions");

            migrationBuilder.DropColumn(
                name: "ParentTransactionId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                table: "FosaTransactions");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                table: "FosaTransactions");

            migrationBuilder.DropColumn(
                name: "InterestForfeited",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropColumn(
                name: "ParentTransactionId",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                schema: "banking",
                table: "DepositTransactions");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                table: "CashMovements");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                table: "CashMovements");

            migrationBuilder.CreateIndex(
                name: "IX_ShareTransactions_TenantId_TransactionType_ReferenceNumber",
                table: "ShareTransactions",
                columns: new[] { "TenantId", "TransactionType", "ReferenceNumber" },
                unique: true,
                filter: "\"ReferenceNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsTransactions_TenantId_Type_ExternalReferenceId",
                schema: "banking",
                table: "SavingsTransactions",
                columns: new[] { "TenantId", "Type", "ExternalReferenceId" },
                unique: true,
                filter: "\"ExternalReferenceId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FosaTransactions_TenantId_Reference",
                table: "FosaTransactions",
                columns: new[] { "TenantId", "Reference" },
                unique: true);
        }
    }
}
