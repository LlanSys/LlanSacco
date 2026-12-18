using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <summary>
    /// Until now, activating a workspace created job roles without a template, also after
    /// MoveAdministratorsToTenantAdministrator had linked the ones that existed. Without the link, their template would be
    /// refused because the name is taken. Version 0 says the template was never applied: no role gains a permission.
    /// </summary>
    public partial class LinkRemainingRolesToTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Roles" r
                SET "ModuleKey" = template.module, "TemplateKey" = template.key, "ConcurrencyStamp" = gen_random_uuid()::text
                FROM (VALUES
                    ('EMPLOYEE (GENERAL)', 'employee', 'core'),
                    ('MEMBERSHIP OFFICER', 'membership-officer', 'membership'),
                    ('COMPLIANCE OFFICER', 'compliance-officer', 'membership'),
                    ('BRANCH MANAGER', 'branch-manager', 'banking'),
                    ('TELLER', 'teller', 'banking'),
                    ('FOSA OFFICER', 'fosa-officer', 'banking'),
                    ('OPERATIONS MANAGER', 'operations-manager', 'banking'),
                    ('TREASURER', 'treasurer', 'banking'),
                    ('BOARD MEMBER', 'board-member', 'banking'),
                    ('CREDIT OFFICER', 'credit-officer', 'loans'),
                    ('CREDIT COMMITTEE MEMBER', 'credit-committee', 'loans'),
                    ('LOAN DISBURSEMENT OFFICER', 'loan-disbursement-officer', 'loans'),
                    ('COLLECTIONS OFFICER', 'collections-officer', 'loans'),
                    ('ACCOUNTANT', 'accountant', 'accounting'),
                    ('FINANCE MANAGER', 'finance-manager', 'accounting'),
                    ('INTERNAL AUDITOR', 'auditor', 'accounting'),
                    ('HR OFFICER', 'hr-officer', 'hr'),
                    ('PAYROLL OFFICER', 'payroll-officer', 'hr'),
                    ('PAYROLL APPROVER', 'payroll-approver', 'hr')
                ) template(name, key, module)
                WHERE r."NormalizedName" = template.name AND r."TemplateKey" IS NULL AND NOT r."IsDeleted";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier version ignores the links.
        }
    }
}
