# Finance module

Expenses, other income, recurring bills, payroll and the profit report.

## Switching it on

1. Restart the API. The `AddFinanceModule` migration runs at startup and only adds tables and columns.
2. Sign in as SuperAdmin, open **Restaurants > the restaurant > Settings > Platform modules**, turn on **Finance module** and save.
3. The Owner and Manager sign out and in again to receive the new permissions.
4. No categories are created for the restaurant. The Owner adds them under **Finance > Finance setup**: at least one expense category before recording costs, and one in the **Staff pay** group before running payroll.

Switching the module off hides it and keeps the records.

## Who can do what

| Permission | Allows | Default roles |
|---|---|---|
| `finance.view` | See expenses, income and recurring bills (without salaries) | Owner, Manager |
| `finance.record` | Add, edit, settle and void entries; record or skip a bill | Owner, Manager |
| `finance.configure` | Categories, recurring bill setup, profit rules | Owner |
| `finance.payroll` | Employees, salaries and every entry in the Staff pay group | Owner |
| `finance.reports` | Profit report | Owner |

A restaurant that customised a role keeps its own list and must add these permissions to that role itself.

## Where each figure comes from

Each amount is read from the table that owns it, so nothing is counted twice.

| Figure | Source |
|---|---|
| Sales, refunds, sales tax | Settled payments, by settlement day |
| Stock cost | Inventory purchases, or inventory usage (branch setting, can be applied to several branches at once) |
| Tips | Tip ledger. In cash flow only, never income |
| Everything else | Finance entries |

Net sales − cost of food and drinks = gross profit. Gross profit + other income − staff pay − running costs = operating profit. Operating profit − tax and finance = net profit.

- Unpaid entries count in profit on their own date, and in cash flow on the day they are paid.
- Days start at midnight East Africa Time (UTC+3).
- Categories in the **Cash only** group (loans, owner deposits and withdrawals, sales tax paid over) appear in cash flow, not in profit.
- Entries are voided with a reason, never deleted.
- A recurring bill counts only after someone records it.

## Limits

- Income tax and pension are not calculated. Enter them as payroll deductions, and record what is paid to the government as an expense.
- Inventory does not store how a delivery was paid, so purchases are treated as paid on arrival.
- When branches share a store, a purchase counts as a cost of the branch that recorded it. Use the inventory usage rule for a fair profit per branch.
- Stock value counts every store the branch uses, so a shared store appears in full in each of its branches and once in the all-branches report.
- Equipment is a cost on the day it is bought; there is no depreciation.
