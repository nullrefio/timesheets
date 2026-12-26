# SCHEMA.md

Generated from the entity definitions (columns, indexes, foreign keys). Physical names are snake_case. Every table also has the audit columns `created_by`, `created_timestamp`, `modified_by`, `modified_timestamp` from `AuditableEntityBase`. **Keep in sync with `Entity/`.**

## app_user

A sign-in account: agency staff, a clinician or a facility approver. The role decides the permissions (see RolePermissions); a clinician or approver row is linked to this account from the other side.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| email | string | max 254; Sign-in name. Unique (case-insensitive by collation).; indexed: AppUserEmail unique |
| password_hash | string | max 300; PBKDF2 hash, iterations.salt.hash. Never leaves the service layer. Empty while the person is invited and has not chosen one. |
| display_name | string | max 200 |
| role | UserRoleConstants |  |
| is_active | bool | Disabled, not deleted: everything the account touched stays attributed to it.; indexed: single |
| last_login_timestamp | DateTime? |  |
| phone_e164 | string? | max 20; Mobile number in E.164 form, for texts. |
| sms_opt_in_timestamp | DateTime? | When the person agreed to texts. Texts are only sent while this is set. |
| sms_consent_text | string? | max 500; The exact consent wording the person agreed to. |
| security_stamp | string | max 40; Changes when the password, role or active flag changes; carried in the JWT, so an old token stops working. |
| failed_login_count | int | Wrong passwords since the last good sign-in. |
| locked_until_timestamp | DateTime? | While in the future the account cannot sign in. |

## clinician

A nurse, physician or other clinician who works assignments and records time. May or may not have a sign-in account.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| app_user_id | uuid? | FK -> app_user.id (restrict); unique; The sign-in account, when the clinician has one. One account per clinician. |
| first_name | string | max 100 |
| last_name | string | max 100; indexed: single |
| email | string? | max 254 |
| phone | string? | max 40 |
| npi | string? | max 10; National Provider Identifier, ten digits.; indexed: ClinicianNpi |
| payroll_file_number | string? | max 20; The employee's number in the payroll provider (ADP "File #"). Needed to export a W-2 clinician; unique when set. |
| worker_type | WorkerTypeConstants | W-2 employee or 1099 contractor; decides the default overtime rule and how payroll treats the pay. |
| is_active | bool |  |

## facility

A client facility that clinicians are placed at, whose managers approve time and who is invoiced.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| name | string | max 200; indexed: single |
| time_zone_id | string | max 60; IANA time-zone id, e.g. America/Chicago. Every day and week of this facility is a local date in this zone. |
| week_start_day | DayOfWeekConstants | First day of a timesheet week. |
| address_line1 | string? | max 200 |
| city | string? | max 100 |
| state | string? | max 2 |
| postal_code | string? | max 10 |
| billing_contact_name | string? | max 200 |
| billing_contact_email | string? | max 254 |
| payment_terms_days | int | Days from issue to due date on an invoice. |
| default_break_minutes | int | The unpaid break a new shift row starts with in the week grid. |
| approver_attestation | bool | When true an approver must type their full name to approve; the approval is then a signed attestation. |
| latitude | decimal? | numeric(9,6). Where the facility is; the clock-in geofence is drawn around it. |
| longitude | decimal? | numeric(9,6) |
| geofence_meters | int | How far from the coordinates a clock punch still counts as on site. Default 300. |
| credential_gate | CredentialGateConstants | Block (default) or Warn: what a submit does when a required credential did not cover a worked day. |
| sms_reply_approval | bool | When true an approver may reply YES to the text message to approve the one timesheet it is about. Default false. |
| invoice_reminders | bool | Whether the billing contacts get a reminder before an invoice is due and after it is overdue. Default true. |
| accounting_customer_id | string? | max 100; The facility's customer id in the accounting system once it has been synced. |
| external_source | string? | max 40; Where the facility came from (Hirehub or another platform), when imported. |
| external_reference | string? | max 100 |
| is_active | bool |  |

## facility_approver

Who may approve a facility's timesheets: an Approver-role account linked to a facility. Approvers see only the facilities they are linked to.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid | FK -> facility.id (restrict) |
| app_user_id | uuid | FK -> app_user.id (restrict) |
| is_active | bool |  |
| is_backup | bool | A backup is asked only after the primary approvers have not answered for four days. Backups can decide at any time. |

## assignment

A clinician placed at a facility between two dates. Carries the overtime rule and owns the rate cards.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| clinician_id | uuid | FK -> clinician.id (restrict) |
| facility_id | uuid | FK -> facility.id (restrict) |
| start_date | DateOnly | indexed: AssignmentClinicianStart, AssignmentFacilityStart |
| end_date | DateOnly | Last day of the assignment, inclusive. |
| overtime_rule | OvertimeRuleConstants |  |
| period_anchor_date | DateOnly? | The first day of one 14-day overtime period, for the 8/80 rule; the first day of a facility week. Null for every other rule. |
| status | AssignmentStatusConstants | indexed: single |
| title | string? | max 200; Role or specialty worked, shown on the invoice. |
| external_source | string? | max 40; Hirehub or another platform, when the assignment was imported (PLAN.md D4).; indexed: AssignmentExternal |
| external_reference | string? | max 100; indexed: AssignmentExternal |
| notes | string? | max 2000 |
| account_manager_user_id | uuid? | FK -> app_user.id (restrict); indexed |

## rate_card

A set of rates in force for an assignment between two dates. A rate type may appear on only one card for any date (see RateCardService).

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| assignment_id | uuid | FK -> assignment.id (restrict) |
| effective_from | DateOnly | indexed: RateCardAssignmentFrom |
| effective_to | DateOnly? | Last day the card applies, inclusive; null for open-ended. |
| name | string? | max 100 |

## rate_line

The pay rate and bill rate for one rate type on a rate card. Hourly types are USD per hour; flat types are USD per shift or per day.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| rate_card_id | uuid | FK -> rate_card.id (restrict) |
| rate_type | RateTypeConstants | indexed: RateLineCardType unique |
| pay_rate | decimal numeric(12,2) |  |
| bill_rate | decimal numeric(12,2) |  |
| stipend_unit | StipendUnitConstants? | For a stipend rate type: whether the rate is per worked day or per week. Null for every other rate type. |

## holiday

A day a facility treats as a holiday; shifts starting on it are paid at the holiday rate where one exists.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid | FK -> facility.id (restrict) |
| date | DateOnly | indexed: HolidayFacilityDate unique |
| name | string | max 100 |

## timesheet

One assignment, one week. Holds the approval status; entries and expenses hang off it. Invoiced and exported timesheets are locked.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| assignment_id | uuid | FK -> assignment.id (restrict) |
| week_start | DateOnly | The facility-local date the week starts on.; indexed: TimesheetAssignmentWeek unique, TimesheetWeekStatus, TimesheetStatusWeek |
| status | TimesheetStatusConstants | indexed: TimesheetWeekStatus, TimesheetStatusWeek |
| submitted_timestamp | DateTime? |  |
| approved_timestamp | DateTime? |  |
| invoice_id | uuid? | FK -> invoice.id (restrict); The invoice that locked this timesheet; null until one is issued, and cleared when it is voided. |
| payroll_batch_id | uuid? | FK -> payroll_batch.id (restrict); The exported payroll batch that carries this timesheet's time; a timesheet is in at most one. |
| paid_minutes | int | Paid minutes across the effective entries. Kept up to date by `DerivedTotals` on every save, so lists can sort and total on it. |
| bill_total | decimal? | What the stored calculation bills. Null until a calculation exists. Kept up to date by `DerivedTotals`. |

## shift_template

A named shift pattern on an assignment ("Days 7a-7p"), used to fill rows in the week grid. Times are facility-local wall-clock, so a pattern means the same hours before and after a daylight-saving change.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| assignment_id | uuid | FK -> assignment.id (restrict); indexed |
| name | string | max 60 |
| start_minute | int | Local start, minutes after midnight (0 to 1439). |
| duration_minutes | int | Wall-clock length in minutes; longer than the time left in the day means the shift ends the next day. |
| unpaid_break_minutes | int |  |
| shift_type | ShiftTypeConstants |  |
| unit | string? | max 100 |

## shift_entry

One shift worked. Start and end are instants (UTC); the facility's zone gives them their local day. Approved time is never edited: a correction is a new entry that replaces this one (AdjustsEntryId).

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| start_timestamp | DateTime | Start instant, UTC.; indexed: ShiftEntryTimesheetStart |
| end_timestamp | DateTime | End instant, UTC. |
| unpaid_break_minutes | int |  |
| shift_type | ShiftTypeConstants |  |
| unit | string? | max 100; Ward or unit worked. |
| note | string? | max 1000 |
| adjusts_entry_id | uuid? | FK -> shift_entry.id (restrict); The entry this one replaces. Null for an ordinary entry. |
| is_void | bool | A void adjustment removes the entry it adjusts and replaces it with nothing. |
| correction_status | CorrectionStatusConstants |  |
| adjustment_reason | string? | max 1000; Why the correction was made. Required on an adjustment. |

## clock_punch

One clock event of a clinician on an assignment: clock in, start or end of a break, clock out. Append-only. Clocking out turns the session into a shift_entry.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| assignment_id | uuid | FK -> assignment.id (restrict); indexed: ClockPunchAssignmentTime |
| kind | ClockPunchKindConstants | ClockIn, ClockOut, BreakStart or BreakEnd. |
| punch_timestamp | DateTime | When the punch happened (server clock, UTC); indexed: ClockPunchAssignmentTime |
| latitude | decimal? | numeric(9,6). The position the browser reported, when allowed. |
| longitude | decimal? | numeric(9,6) |
| accuracy_meters | int? | The device's own estimate of the error. |
| location_status | ClockLocationConstants | Inside, Outside, NotShared or NoGeofence. |
| distance_meters | int? | Straight-line distance from the facility's coordinates, when both are known. |
| shift_entry_id | uuid? | On a clock-out, the shift it produced. No FK, so deleting the entry keeps the evidence. |

## timesheet_attestation

A signature on a timesheet: the clinician's certification at submit, or the approver's sign-off at approval. Append-only; the statement text is stored as it was shown.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| role | AttestationRoleConstants | Clinician or Approver. |
| user_id | uuid? | The signing account. No FK, so the record outlives the account. |
| typed_name | string | max 200. The name as typed; for an approver who did not type one, the account name. |
| was_typed | bool | False when typed_name is the account name recorded without typing. |
| statement_version | int | Which wording was shown. |
| statement_text | string | max 500. The exact wording. |
| submission_number | int | 1 for the first submit; a resubmit after a rejection gets the next number. |
| attested_timestamp | DateTime |  |
| ip_address | string? | max 64. When the request pipeline recorded one. |
| user_agent | string? | max 500. |
| via_approval_link | bool | True when an approver signed from the emailed private link. |

## approval_event

Append-only history of a timesheet: every submit, approve, reject and correction, with who and when. Never updated or deleted.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| event_type | ApprovalEventTypeConstants |  |
| occurred_timestamp | DateTime | indexed: ApprovalEventTimesheetTime |
| actor_user_id | Guid? | The acting account. A bare Guid with no FK, so history outlives the account. |
| actor_name | string | max 200; Name of the actor at the time, kept as a snapshot. |
| via_approval_link | bool | True when the approver acted from an emailed private link rather than a signed-in session. |
| reason | string? | max 2000 |
| shift_entry_id | Guid? | The correction entry this event concerns, when it concerns one. A bare Guid. |

## approval_link

An emailed private link letting a facility approver approve or reject one timesheet without signing in. Only the token hash is stored; it expires and works once.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| approver_user_id | Guid | The approver account the link was sent to. A bare Guid.; indexed: single |
| token_hash | string | max 100; SHA-256 of the token, base64. The token itself is never stored.; indexed: ApprovalLinkTokenHash unique |
| short_code | string? | max 16; The 12-character code a text message carries (`/a/<code>`). Accepted wherever the token is, and expires with it.; indexed: ApprovalLinkShortCode unique |
| expires_timestamp | DateTime |  |
| used_timestamp | DateTime? |  |

## expense

A mileage, travel or lodging expense recorded against a timesheet. Approved with the timesheet; billable ones go on the invoice, all of them go to payroll as reimbursements.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| expense_type | ExpenseTypeConstants |  |
| expense_date | DateOnly |  |
| description | string | max 500 |
| pay_amount | decimal numeric(12,2) | What the clinician is paid. For mileage: miles x pay_rate_per_mile, rounded half away from zero. |
| bill_amount | decimal numeric(12,2) | What the facility is billed: mileage at the facility rate, other types at pay_amount plus the facility's expense markup. |
| miles | decimal? | Miles driven, for a mileage expense. |
| pay_rate_per_mile | decimal? numeric(8,5) | Dollars per mile resolved when the expense was saved. |
| bill_rate_per_mile | decimal? numeric(8,5) | Dollars per mile billed, resolved when the expense was saved. |
| from_text | string? | max 200. Mileage origin. |
| to_text | string? | max 200. Mileage destination. |
| is_billable | bool | True when the facility is charged for it. |
| adjusts_expense_id | uuid? | FK -> expense.id (restrict). Set on a correction row; points at the expense it replaces. |
| is_void | bool | A correction that removes the expense it points at. |
| correction_status | CorrectionStatusConstants | NotApplicable on an original; Pending, Approved, Rejected or Withdrawn on a correction. |
| adjustment_reason | string? | max 500. Why the correction was requested. |

## mileage_rate

A mileage rate in cents per mile from a date. Scope Default applies to everyone, Facility to one facility (what it is billed), Assignment to one assignment (what the clinician is paid). The latest row on or before the expense date wins.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| scope | MileageRateScopeConstants | Default, Facility or Assignment. |
| facility_id | uuid? | FK -> facility.id (restrict). Set for scope Facility. |
| assignment_id | uuid? | FK -> assignment.id (restrict). Set for scope Assignment. |
| effective_from | DateOnly |  |
| cents_per_mile | decimal numeric(8,3) |  |

## expense_policy

A facility's limits for one expense type.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid | FK -> facility.id (restrict). Unique with expense_type. |
| expense_type | ExpenseTypeConstants |  |
| max_per_item | decimal? numeric(12,2) | Largest single expense. |
| max_per_day | decimal? numeric(12,2) | Largest total for the type on one date. |
| receipt_required_over | decimal? numeric(12,2) | Receipt needed above this amount; 75.00 when unset. |

## timesheet_document

A scan or photo of the facility's paper timesheet, kept with the week as backup and stored in the database for the proof of concept.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict); indexed |
| file_name | string | max 260 |
| content_type | string | max 100; pdf, jpeg, png or heic, decided by the file's first bytes |
| size_bytes | int | at most 10 MB |
| content | byte[] |  |
| uploaded_by_user_id | uuid? | No FK. |
| extraction_status | DocumentExtractionStatusConstants | NotAttempted (no reader configured), Unsupported (HEIC, or an image over 5 MB), Succeeded or Failed. |
| extraction_message | string? | max 500; A sentence for the clinician about what happened. |
| extraction_json | string? | The reader's validated answer (suggested shifts, signer name, notes). Suggestions only; never a shift. |
| extracted_timestamp | DateTime? | When the reader's answer was stored. |

## expense_receipt

A receipt file attached to an expense, stored in the database for the proof of concept.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| expense_id | uuid | FK -> expense.id (restrict) |
| file_name | string | max 260 |
| content_type | string | max 100 |
| size_bytes | int |  |
| content | byte[] |  |

## calculated_line

Pay-engine output for a timesheet: one line per rate type and rate pair. Replaced wholesale on every approval; never edited by hand.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict) |
| rate_type | RateTypeConstants | indexed: CalculatedLineTimesheetType |
| minutes | int | Paid minutes for an hourly type; 0 for a flat type. |
| units | decimal | Shifts or days for a flat type; 0 for an hourly type. |
| pay_rate | decimal numeric(12,2) |  |
| bill_rate | decimal numeric(12,2) |  |
| pay_amount | decimal numeric(12,2) |  |
| bill_amount | decimal numeric(12,2) |  |
| sort_order | int |  |

## invoice

A facility invoice for a period. A draft has no number; issuing assigns the next gap-free number for the year and locks its timesheets.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid | FK -> facility.id (restrict) |
| status | InvoiceStatusConstants | indexed: InvoiceFacilityStatus, InvoiceStatusIssued |
| invoice_number | string? | max 20; e.g. 2026-000123. Null while a draft. Unique among issued invoices (filtered index, see InvoiceConfiguration). |
| invoice_year | int? | The calendar year the number was drawn from. |
| period_start | DateOnly | indexed: InvoiceFacilityPeriod |
| period_end | DateOnly |  |
| issued_timestamp | DateTime? | indexed: InvoiceStatusIssued |
| due_date | DateOnly? |  |
| paid_timestamp | DateTime? |  |
| voided_timestamp | DateTime? |  |
| void_reason | string? | max 1000 |
| notes | string? | max 2000 |
| total | decimal | The sum of the line amounts. Kept up to date by `DerivedTotals` so lists can sort on it. |
| paid_amount | decimal | The sum of the payments recorded against the invoice. Kept up to date by the service so lists can sort on it. |
| payment_url | string? | max 500; The card and ACH payment page made when the invoice was issued. Null when no provider is configured or it failed. |
| payment_link_id | string? | max 100; The provider's id for the payment page. |
| sent_timestamp | DateTime? | When the invoice was last emailed to the facility's billing contacts. |
| reminder_stage | int | The last reminder sent: 0 none, 1 three days before the due date, 2 on it, 3 seven days after, 4 fourteen days after. |
| accounting_external_id | string? | max 100; The invoice's id in the accounting system once it has been synced. |

## invoice_line

One billed line. The billing ledger: what has been billed for a timesheet is the sum of these lines over issued invoices, which is how a later correction becomes a credit or debit.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| invoice_id | uuid | FK -> invoice.id (restrict) |
| sort_order | int | indexed: InvoiceLineInvoiceSort |
| kind | InvoiceLineKindConstants |  |
| timesheet_id | Guid? | The timesheet this bills. A bare Guid, so the ledger survives anything done to the timesheet.; indexed: InvoiceLineTimesheet |
| clinician_id | Guid? |  |
| assignment_id | Guid? |  |
| expense_id | Guid? |  |
| description | string | max 500 |
| rate_type | RateTypeConstants? |  |
| minutes | int | Negative on a credit. |
| units | decimal |  |
| bill_rate | decimal numeric(12,2) |  |
| amount | decimal numeric(12,2) | Rounded at line level, half away from zero. Negative on a credit. |

## payroll_batch

A pay period's export: the approved time and reimbursable expenses handed to the payroll provider. Calculates gross only.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| period_start | DateOnly | indexed: PayrollBatchPeriod |
| period_end | DateOnly | indexed: PayrollBatchPeriod |
| pay_date | DateOnly? |  |
| status | PayrollBatchStatusConstants | indexed: single |
| exported_timestamp | DateTime? |  |
| export_file_name | string? | max 200 |
| notes | string? | max 2000 |

## payroll_batch_line

One pay line in a batch. The pay ledger: what has been paid for a timesheet is the sum of these lines over exported batches.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| payroll_batch_id | uuid | FK -> payroll_batch.id (restrict) |
| sort_order | int | indexed: PayrollBatchLineBatchSort |
| kind | PayrollLineKindConstants |  |
| timesheet_id | Guid? | A bare Guid, as on InvoiceLine.; indexed: PayrollBatchLineTimesheet |
| clinician_id | Guid | indexed: single |
| assignment_id | Guid? |  |
| expense_id | Guid? |  |
| description | string | max 500 |
| rate_type | RateTypeConstants? |  |
| minutes | int | Negative on a credit. |
| units | decimal |  |
| pay_rate | decimal numeric(12,2) |  |
| amount | decimal numeric(12,2) | Gross; rounded at line level. Negative on a credit. |
| non_taxable | bool | True for an allowance (meals, housing, per diem): the export maps it to a non-taxable earnings code. |

## invoice_number_counter

The last invoice number drawn for a calendar year. Incremented inside the issuing transaction under a row lock, so a rolled-back issue gives its number back and numbering has no gaps (a PostgreSQL sequence would not).

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| year | int | indexed: InvoiceNumberCounterYear unique |
| last_number | int |  |

## state_overtime_default

The overtime preset a new assignment starts with for a facility in a state. A row here replaces the built-in default for that state; a state with neither gets the federal weekly rule.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| state | string | max 2; Two-letter postal abbreviation, upper case.; unique |
| rule | OvertimeRuleConstants |  |
| note | string? | max 300; Why, in a sentence the assignment page shows next to the default. |

## overtime_wage_setting

A dated wage a rule compares the regular pay rate with: today only the Nevada minimum wage (key `NevadaMinimumWage`). The latest row on or before the week's first day applies.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| key | string | max 50; indexed: OvertimeWageSettingKeyDate |
| effective_from | DateOnly | First day the wage applies.; indexed: OvertimeWageSettingKeyDate |
| amount | decimal | numeric(8,2); Dollars per hour. |
| note | string? | max 300; Where the figure comes from. |

## assignment_rule_change

The assignment's overtime rule being set or changed, with who and why. Append-only; the first row says how the assignment got its rule (the state default, or an override of it).

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| assignment_id | uuid | FK -> assignment.id (restrict); indexed |
| from_rule | OvertimeRuleConstants | Unknown on the row written when the assignment was created. |
| to_rule | OvertimeRuleConstants |  |
| reason | string | max 500 |
| changed_by_user_id | uuid? |  |
| changed_by_name | string? | max 200 |
| changed_timestamp | DateTime |  |

## gsa_per_diem

The federal (GSA) per diem maximums for one place in one fiscal year: lodging for each calendar month and the daily meals and incidentals (M&IE) rate. Rows come from the GSA Per Diem API; a row replaces the built-in snapshot for the same year, state and place.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| fiscal_year | int | October to September, named for the year it ends in; unique with state and locality |
| state | string | max 2 |
| locality | string | max 200; The place GSA names, e.g. "Boston / Cambridge". |
| counties | string? | max 400 |
| meals_and_incidentals | decimal numeric(8,2) | Dollars per day. |
| lodging_jan | decimal numeric(8,2) |  |
| lodging_feb | decimal numeric(8,2) |  |
| lodging_mar | decimal numeric(8,2) |  |
| lodging_apr | decimal numeric(8,2) |  |
| lodging_may | decimal numeric(8,2) |  |
| lodging_jun | decimal numeric(8,2) |  |
| lodging_jul | decimal numeric(8,2) |  |
| lodging_aug | decimal numeric(8,2) |  |
| lodging_sep | decimal numeric(8,2) |  |
| lodging_oct | decimal numeric(8,2) |  |
| lodging_nov | decimal numeric(8,2) |  |
| lodging_dec | decimal numeric(8,2) |  |
| refreshed_timestamp | DateTime? | When the Per Diem API was last asked. |

## notification_message

One email or text the system sent, or kept when no provider took it. Every message is stored and shows in the recipient's in-app inbox; the body of an approval request holds a live approval link, so rows are readable only by the recipient and Admin.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| queued_timestamp | DateTime | When the message was queued, by the application clock (so seeded history can be dated in the past).; indexed: NotificationMessageQueued |
| kind | NotificationKindConstants |  |
| channel | NotificationChannelConstants | Email or Sms. |
| recipient_user_id | Guid? | The account whose inbox shows the message; null for a recipient with no account.; indexed: NotificationMessageRecipient |
| recipient_name | string | max 200 |
| recipient_address | string | max 254; The email address, or the E.164 number for a text. |
| subject | string | max 300 |
| html_body | string? | unbounded; The HTML email body. Null for a text. |
| text_body | string | unbounded; Plain-text alternative, or the text of an SMS. |
| related_entity_type | string? | max 50; `Timesheet` or `Invoice`; indexed: NotificationMessageRelated (with related_entity_id) |
| related_entity_id | Guid? |  |
| delivery_status | NotificationDeliveryStatusConstants | Pending (waiting for the dispatch job), Sent, Stored (inbox only: capture mode, a suppressed domain, or no provider configured) or Failed.; indexed: NotificationMessageDelivery (with next_attempt_timestamp) |
| attempt_count | int |  |
| next_attempt_timestamp | DateTime? | When the dispatch job may next try a pending message. |
| sent_timestamp | DateTime? |  |
| provider_message_id | string? | max 100; indexed: NotificationMessageProviderId |
| provider_status | string? | max 50; The provider's own status word (`queued`, `delivered`, `undelivered`). |
| last_error | string? | max 500 |
| read_timestamp | DateTime? | When the recipient opened it in the inbox. |
| cc_addresses | string? | max 1000; Other addresses copied on an email, separated by semicolons. Null for none. |

## notification_preference

Whether one account gets one kind of message by email and by text. A kind with no row uses the kind's default.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| app_user_id | Guid | indexed: NotificationPreferenceUserKind unique (with kind) |
| kind | NotificationKindConstants |  |
| email_on | bool |  |
| sms_on | bool | Only honoured while the account has a number and a stored opt-in. |

## user_token

A one-time token for an account: an invitation, a password reset or a sign-in link. Only the token's hash is stored; it expires and works once.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| app_user_id | Guid | indexed: UserTokenUserPurpose (with purpose) |
| purpose | UserTokenPurposeConstants |  |
| token_hash | string | max 100; SHA-256 of the token, base64. Unique. The token itself is never stored. |
| short_code | string? | max 16; Stands for the same token in a text message. Unique. |
| issued_timestamp | DateTime | Counts a person's recovery requests per hour. |
| expires_timestamp | DateTime |  |
| used_timestamp | DateTime? |  |

## credential_type

A kind of licence, certificate or clearance a clinician can hold (RN licence, BLS, ACLS, TB test...). Retired, never deleted.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| name | string | max 100; indexed: unique |
| requires_state | bool | True for a licence issued per state: only a credential for the facility's state counts. |
| is_active | bool | A retired type is no longer required anywhere. |

## clinician_credential

One credential a clinician holds: its dates, the uploaded document and who checked it. A renewal is a new expiry date on the same row, which clears the reminders already sent.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| clinician_id | uuid | FK -> clinician.id (restrict); indexed: single |
| credential_type_id | uuid | FK -> credential_type.id (restrict); indexed: single |
| state | string? | max 2; The issuing state, for a type that requires one. |
| number | string? | max 100 |
| issued_date | DateOnly? |  |
| expires_date | DateOnly? | The last valid day; null when it does not expire.; indexed: single |
| file_name | string? | max 260 |
| content_type | string? | max 100; PDF, JPEG or PNG, judged by the file's own bytes. |
| size_bytes | int? |  |
| content | byte[]? | The document. |
| verified_by_user_id | Guid? | Staff account that checked the document. A bare Guid. |
| verified_by_name | string? | max 200 |
| verified_timestamp | DateTime? | Cleared when the clinician changes what was verified. |
| reminded_at | string? | max 20; The expiry thresholds already reminded about, e.g. "30,14". |

## credential_requirement

A credential type required of clinicians placed at a facility (a default for every assignment there) or on one assignment. Exactly one of facility_id and assignment_id is set; an assignment's requirements add to its facility's.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid? | FK -> facility.id (restrict); indexed: single; unique with credential_type_id |
| assignment_id | uuid? | FK -> assignment.id (restrict); indexed: single; unique with credential_type_id |
| credential_type_id | uuid | FK -> credential_type.id (restrict); indexed: single |

## approver_delegation

An approver who is out of office. From the start date to the end date (both inclusive) the delegate is asked as well and can decide what the approver could. Null facility means every facility the approver is linked to.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| from_user_id | uuid | FK -> app_user.id (restrict); indexed: single |
| to_user_id | uuid | FK -> app_user.id (restrict); indexed: single |
| facility_id | uuid? | FK -> facility.id (restrict); indexed: single |
| start_date | date | |
| end_date | date | |

## timesheet_flag

Something unusual about a timesheet that a person should look at. Rewritten when the timesheet is submitted or recalculated; an acknowledgement is kept while the same situation (the fingerprint) remains.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| timesheet_id | uuid | FK -> timesheet.id (restrict); unique with fingerprint |
| kind | TimesheetFlagKindConstants | LongShift, ShortRest, OverlapsOtherAssignment, OverTemplate, NoBreak, PunchOutsideFence, CredentialOverride, ExpenseOverPolicy, HolidayWithoutRate |
| severity | FlagSeverityConstants | Info, Warning, Alert |
| shift_entry_id | uuid? | The shift it is about. A bare id: a correction can replace the entry. |
| expense_id | uuid? | The expense it is about. |
| fingerprint | string | max 100; kind plus the entry or day. Unique per timesheet. |
| message | string | max 500 |
| acknowledged_timestamp | timestamptz? | |
| acknowledged_by_user_id | uuid? | A bare id. |
| acknowledged_by_name | string? | max 200 |
| acknowledgement_note | string? | max 500 |

## payroll_export_setting

How payroll files identify the company to the provider. At most one row.

| column | type | notes |
|---|---|---|
| id | uuid | primary key |
| company_code | string | max 10; the provider's company code |
| batch_id_prefix | string | max 10; starts every batch id in a file |
| contractor_account | string | max 100; bill account for contractor time; empty means the built-in name |
| expense_account | string | max 100; bill account for contractor expenses; empty means the built-in name |
| pay_frequency | PayFrequencyConstants | how often clinicians are paid; Unknown until entered |
| pay_anchor_date | DateOnly? | one real pay date a weekly or every-two-weeks schedule counts from |

## payroll_code_map

The provider's code for a kind of pay. A row replaces the built-in code for its key.

| column | type | notes |
|---|---|---|
| id | uuid | primary key |
| key | string | max 40; unique; for example `Rate:Holiday`, `Expense:Mileage` |
| code | string | max 10; empty means no code |

## invoice_payment

Money received against an invoice. The payments of an invoice add up to its `paid_amount`; the invoice is Paid once they cover its total. A manual payment can be deleted if it was entered wrongly; a payment reported by the payment provider cannot.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| invoice_id | uuid | FK -> invoice.id (restrict); indexed: single |
| amount | decimal | |
| received_date | date | The day the money arrived. |
| method | InvoicePaymentMethodConstants | Unknown, Check, Ach, Wire, Card, Other |
| source | InvoicePaymentSourceConstants | Unknown, Manual, Stripe |
| reference | string? | max 200; A check number, ACH trace or wire reference. |
| provider_payment_id | string? | max 100; The provider's id for the payment; unique when set, so a repeated webhook is recorded once. |
| recorded_by_name | string | max 200 |
| accounting_external_id | string? | max 100; The payment's id in the accounting system once it has been synced. |

## facility_billing_contact

A person at a facility who is sent its invoices, besides the main billing contact on the facility itself. A cc contact is copied on the message to the main contact; any other contact gets a message of their own.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| facility_id | uuid | FK -> facility.id (restrict); indexed: single |
| name | string | max 200 |
| email | string | max 254 |
| is_cc | bool | |

## accounting_connection

The OAuth refresh token for a connected accounting system. QuickBooks Online issues a new refresh token each time one is used, so the latest is kept here; with no row the token from configuration is used. One row per provider.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| provider | string | max 30; For example `QuickBooksOnline`. Unique. |
| realm_id | string | max 50 |
| refresh_token | string | max 2000 |

## audit_event

One change worth answering for later. Append-only. Approvals, signatures, overtime rule changes and payments reported by the payment provider already have their own history tables and are not repeated here; the audit trail reads them in place.

| Column | Type | Notes |
|---|---|---|
| id | uuid | primary key |
| occurred_timestamp | DateTime | indexed: single |
| actor_user_id | Guid? | The acting account. A bare Guid with no FK, so history outlives the account. Null for the system. |
| actor_name | string | max 200; Name of the actor at the time, kept as a snapshot. |
| actor_role | UserRoleConstants? | The actor's role at the time. Null for the system. |
| ip_address | string? | max 64 |
| entity_kind | AuditEntityKindConstants | indexed: AuditEventEntity |
| entity_id | uuid | indexed: AuditEventEntity |
| assignment_id | Guid? | The assignment this change belongs to, when it has one, so an assignment's trail can include its rate cards. A bare Guid.; indexed: single |
| action | AuditActionConstants | |
| summary | string | max 500 |
| changes_json | string? | max 8000; JSON array of `{ "field", "before", "after" }` for the fields that changed; null when the action has no before and after. |
