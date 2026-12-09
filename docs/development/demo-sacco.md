# Demo SACCO and the clean slate

We test LlanSacco with one fictional SACCO, **Jamii Reference SACCO**. Its name, people and money are made up. The way it works is not: every workflow, ledger entry, approval and calculation must follow real SACCO practice, because that is what we are proving before real SACCOs use the app.

| May be fictional | Must be real practice |
| --- | --- |
| SACCO name, members, staff, contact details | Who may do what, and who must approve it |
| Balances, deposits, loans, dates | Double-entry postings and the accounts they use |
| Rates and limits chosen for the demo | How interest, penalties, dividends and tax are calculated |

The demo's policies are in [reference default decisions](../architecture/reference-sacco-default-decisions.md). What posts to the ledger, and the known gaps, are in the [posting inventory](../architecture/production-readiness-phase-2-posting-inventory.md). The rules follow common Kenyan practice but have not been reviewed by an accountant or a regulator.

## What is in the demo today

All of it is in the first workspace ("Default Tenant"), which is also the workspace platform staff sign in to.

| Data | Where it comes from |
| --- | --- |
| Members, staff, products, deposits and loans | `scripts/seed-reference-acceptance.ps1`, run by hand. It refuses any address but this computer unless told otherwise. |
| KES 1,000,000 in the bank, with share capital and retained earnings of KES 500,000 each (journal `OB-001`) | `ChartOfAccountsSeed`. **Built into the migrations, so every new database gets it.** |
| Three employees and their departments | `EmployeeSeed` and `DepartmentSeed`, also built into the migrations. Replace these with made-up people: they carry personal contact details. |
| 2025 fees of KES 240,000 (journal `DEMO-INC-2025`) and KES 48,000 moved to the statutory reserve (`DEMO-RES-2025`), with 2025 locked | The fees were entered by hand. The reserve journal was too, then reversed (`DEMO-RES-2025-REV`) and replaced using the Reserve transfer button. |
| Dalia Njeri (`M000004`) is not resident in Kenya for tax | Set on screen to test non-resident tax rates |
| Core capital of about KES 1.4 million | Below the legal KES 10 million, so the next demo dividend cannot be approved until the demo's minimum is lowered in Banking Settings. Its ratios meet the legal minimums. |
| Jamii Share Capital (`JSC`): Amani KES 100,000 from 1 January 2025, Baraka KES 50,000 from 2 July 2025 | Bought on screen, then the dates of the purchases and their journals were changed in the local database. Only ever do this to demo data. |
| A 10% dividend for 2025, KES 12,506.85 before tax, approved by Halima and paid | Entered by hand to test dividends |
| The development administrator | Development identity seed settings |

## Clean slate before real SACCOs

Do this once the demo has passed. There is no button for it yet, and deleting rows is not enough: a new database would bring the built-in data back.

1. **Agree that testing is finished.** Record what was tested and back up the demo database.
2. **Remove the built-in demo data.** Take journal `OB-001`, its lines and the sample employees out of the seeds, with a migration that removes them. Keep the chart of accounts, permissions and menus.
3. **Start from a new, empty database.** Do not clean up the demo one. Turn the development identity seed off.
4. **Check it is empty:** no members, savings, loans, journals, employees or failed postings.
5. **Create each real SACCO as its own workspace.** It gets a chart of accounts with no balances. Load its real opening balances through the [opening-balance import](../architecture/production-readiness-phase-2-opening-balances-plan.md).
6. **Keep the demo elsewhere.** Run it on its own database, never beside real SACCOs.

A real SACCO cannot go live on the demo's policies; it must confirm its own.
