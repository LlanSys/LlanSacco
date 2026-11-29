using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddIntegrationErrorSourceEventId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceEventId",
                table: "AccountingIntegrationErrors",
                type: "uuid",
                nullable: true);

            // Existing dead-letter records get their source identity from the saved payload, so a retry or reissue
            // resolves the original record instead of adding a new one.
            migrationBuilder.Sql("""
                UPDATE "AccountingIntegrationErrors"
                SET "SourceEventId" = CAST("EventPayload"::jsonb ->> 'EventId' AS uuid)
                WHERE "SourceEventId" IS NULL
                  AND "EventType" IN ('LoanDisbursedIntegrationEvent', 'LoanRepaymentIntegrationEvent', 'GuarantorRecoveryCompletedIntegrationEvent')
                  AND "EventPayload" LIKE '{%'
                  AND ("EventPayload"::jsonb ->> 'EventId') ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$';

                UPDATE "AccountingIntegrationErrors"
                SET "SourceEventId" = CAST("EventPayload"::jsonb ->> 'MemberTransactionId' AS uuid)
                WHERE "SourceEventId" IS NULL
                  AND "EventType" = 'MemberTransactionPostedIntegrationEvent'
                  AND "EventPayload" LIKE '{%'
                  AND ("EventPayload"::jsonb ->> 'MemberTransactionId') ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AccountingIntegrationErrors_TenantId_EventType_SourceEventId",
                table: "AccountingIntegrationErrors",
                columns: new[] { "TenantId", "EventType", "SourceEventId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AccountingIntegrationErrors_TenantId_EventType_SourceEventId",
                table: "AccountingIntegrationErrors");

            migrationBuilder.DropColumn(
                name: "SourceEventId",
                table: "AccountingIntegrationErrors");
        }
    }
}
