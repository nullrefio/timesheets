# Payroll layouts

Internal reference for the files `PayrollBatch` can write (Step 41). Layouts are classes in
`Features/PayrollBatch/Layouts` that implement `IPayrollExportLayout` and are listed in `PayrollExportLayouts.All`.
Each is a pure function of a `PayrollExportContext` (the batch's lines, the clinicians, the settings), so each has
golden-text tests in `Services.Core.Tests/PayrollLayoutTests.cs` with no database.

| Key | File | Covers |
|---|---|---|
| `Generic` | `payroll-{start}-{end}-{id}.csv` | every line, every clinician |
| `AdpWorkforceNow` | `PR{co}EPI.csv` | W-2 only |
| `ContractorPayments` | `contractor-bills-{start}-{end}.csv` | 1099 only |

A layout never writes a file that has `Problems`. Problems name the people or kinds of pay at fault; `Warnings` do not stop a file.
All text cells go through `CsvFormat.SanitizeText` (a leading `=`, `+`, `-`, `@`, tab or carriage return gets an apostrophe).

## ADP Workforce Now (`AdpWorkforceNow`)

Source: ADP's paydata import ("EPI") as described in the public integration guides of vendors that write it
(7shifts "ADP Workforce Now (US) Payroll Export", Time Portal "ADP Workforce Now Payroll Export"). **Not** taken from a customer's own ADP template:
confirm the points marked *unverified* against the template ADP gives the customer before a first live import.

Columns, in order:

`Co Code, Batch ID, File #, Employee Name, Temp Rate, Reg Hours, O/T Hours, Hours 3 Code, Hours 3 Amount, Hours 4 Code, Hours 4 Amount, Earnings 3 Code, Earnings 3 Amount, Earnings 4 Code, Earnings 4 Amount, Earnings 5 Code, Earnings 5 Amount`

- `Co Code`: the company code from `payroll_export_setting` (two or three letters or digits). Required.
- `Batch ID`: the batch id prefix (default `TS`) and the last day of the pay period as `MMdd`, e.g. `TS1018`. *Unverified:* ADP's maximum length; the id is kept to eight characters or fewer.
- `File #`: `clinician.payroll_file_number`. Required for every W-2 clinician in the batch.
- `Employee Name`: `Last, First`. For the reviewer; not a matching key.
- `Temp Rate`: written only when every regular line for the clinician in the batch has the same pay rate; otherwise blank and ADP pays the employee's own rate (a warning says so).
- `Reg Hours`, `O/T Hours`: summed from Regular and Overtime lines, credits negative.
- `Hours 3`, `Hours 4`: coded hours from double time, holiday, on-call and call-back lines, merged by code.
- `Earnings 3` to `Earnings 5`: coded earnings from flat shift, flat day, stipends and expense reimbursements, merged by code. Amounts are gross dollars.
- One row per employee per batch. An employee with more codes than the columns hold gets continuation rows (same company, batch and file number, no regular or overtime hours); a warning names them. *Unverified:* that ADP adds together rows that share a file number.
- File name: `PR` + company code + `EPI.csv`; a two-character company code is padded with an underscore (`PRAB_EPI.csv`). The plan named `EPI{co}{batch}.csv`, which is ADP's multi-file convention; the single-file name is what the guides document.
- W-2 only. Lines for 1099 contractors are left out and a warning says how many.

Codes for each kind of pay come from `PayrollExportDefaults` (built in) and `payroll_code_map` (staff overrides, `/settings/payroll`). Regular and overtime hours need no code. A blank code stops the export and names the kind of pay.

## Contractor bills (`ContractorPayments`)

QuickBooks Online's bill import. One bill per contractor per batch, one row per bill line:

`BillNo, Vendor, BillDate, DueDate, Memo, Account, LineDescription, LineAmount`

- `BillNo`: `{prefix}-{period end yyyyMMdd}-{nnn}`, numbered in the order contractors appear (last name, first name).
- `Vendor`: `First Last`. QuickBooks matches or creates the vendor by this name.
- `BillDate`, `DueDate`: the batch's pay date, or the last day of the period when there is none. Payment terms are not written.
- `Memo`: `Week of {date}; {assignment title} at {facility}`.
- `Account`: `payroll_export_setting.contractor_account` (default `Contract Labor`) for time, `expense_account` (default `Reimbursed Expenses`) for expense lines.
- `LineAmount`: gross dollars, credits negative.
- 1099 only. W-2 lines are left out with a warning.

## Generic (`Generic`)

The original CSV, unchanged: `batch_id, period_start, period_end, pay_date, clinician_id, last_name, first_name, worker_type, line_kind, week_start, description, rate_type, minutes, hours, units, pay_rate, gross_amount, non_taxable`.
One row per line, CRLF, UTF-8 with a byte-order mark, credits negative.

## Adding a layout

1. Add a class in `Layouts/` implementing `IPayrollExportLayout`; return rows as the file will hold them and put anything that stops the file in `Problems`.
2. Register it in `PayrollExportLayouts.All`.
3. Add golden-text tests in `PayrollLayoutTests`. Record the spec and what is unverified in this file.
