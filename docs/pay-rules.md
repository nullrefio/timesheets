# Pay rules

How `CalculateTimesheet` turns one approved timesheet into `calculated_line` rows. This file is the
**specification** for the pay engine: every worked example below is a test case (PLAN.md step 13),
and the engine must agree with it to the cent. If the engine and this file disagree, the file wins
until someone changes it on purpose.

The engine calculates **gross hours and amounts only**. Tax, withholding, benefits and payment
belong to the payroll provider and the accounting system.

## 1. Vocabulary

| Term | Meaning |
|---|---|
| Facility zone | The `DateTimeZone` on the facility. Every "day" and "week" below is a local date in this zone. |
| Timesheet week | Seven consecutive local dates starting on the facility's configured week-start day. |
| Shift filing | A shift belongs to the timesheet week and the local date of its **start**. Nothing is split at midnight or at a week boundary. |
| Paid minutes | `(end - start)` measured on the timeline (Instants), minus `unpaid_break_minutes`. Elapsed time, not wall-clock difference, so a daylight-saving change makes a night 11 or 13 hours, not 12. |
| Rate card | The `rate_line` rows for the assignment. A rate line has a `rate_type`, a pay rate, a bill rate and an effective-from date (and optional effective-to). |
| Rate selection | A shift's rate for each rate type is the rate line in force on the shift's **start** local date. A rate change takes effect on the date, never mid-shift. |

Minutes are integers. Hours are always `minutes / 60` and are never rounded before the amount is
computed.

## 2. Shift types and rate types

| Shift type | Counts toward overtime? | Paid at |
|---|---|---|
| `Regular` | Yes | Regular, overtime, double-time or holiday rate, by section 4 and 5 |
| `OnCall` | No | On-call rate per hour |
| `CallBack` | No | Call-back rate per hour |
| `FlatShift` | No | Flat per-shift rate, one unit per shift |
| `FlatDay` | No | Flat per-day rate, one unit per distinct local date with a flat-day shift |

`OnCall`, `CallBack` and flat shifts are paid at their own rate and are excluded from every
threshold below. They neither consume regular hours nor become overtime. (A recorded simplification:
real agreements sometimes count call-back hours as hours worked. The agreement is not modelled.)

Rate types on a rate card: `Regular`, `Overtime`, `DoubleTime`, `Holiday`, `OnCall`, `CallBack`,
`FlatShift`, `FlatDay`, and the three allowances `MealsStipend`, `HousingStipend` and `PerDiem`
(section 2a).

**Decision recorded here (the plan lists no double-time rate):** `DoubleTime` is a rate type, because
the California rule produces it. If the rate card has no `DoubleTime` line, the rate is 2.0 x the
`Regular` rate; if it has no `Overtime` line, the rate is 1.5 x the `Regular` rate. A missing
`Regular` line on a timesheet that needs one is an error, not a zero.

## 2a. Stipends and per diem

`MealsStipend`, `HousingStipend` and `PerDiem` are allowances, not wages. A rate-card line for one of
them carries a pay rate, a bill rate and a unit, `Day` or `Week`.

- **No line, no stipend.** A stipend is paid only when the rate card has a line for it in force. A
  missing line is not an error.
- **Per day.** One unit for each distinct local date that has a worked shift: any shift that is
  not `OnCall` and has paid time, or a flat shift or flat day. A day with only on-call time earns
  nothing. The rate in force on that date applies, so a rate change mid-week gives two lines.
- **Per week.** One unit for the week when it has at least one worked day, at the rate in force on
  the first worked day. In a partial first or last week of the assignment the unit is prorated: the
  days of the week inside the assignment's dates divided by seven (an assignment starting on
  Wednesday is 5/7 of a unit in its first week).
- **Output.** Stipends are lines like any other (`units`, no minutes), so invoices, the correction
  ledger and payroll batches carry them with no extra rules. Payroll lines for them have
  `non_taxable = true`, and the CSV has a `non_taxable` column, for the export's earnings-code mapping.
  Stipends never count toward overtime and never change the overtime rate.
- **Federal maximums.** The rate card editor shows the GSA per diem maximum for the facility's city
  and the month of the card's start date (lodging per night, M&IE per day) and flags a stipend above
  it: meals against M&IE, housing against lodging, per diem against both, times seven for a weekly
  unit. Going over is allowed; it is flagged, not blocked. Maximums come from the `gsa_per_diem`
  table (filled by the GSA Per Diem API when `Gsa__ApiKey` is set), then a built-in fiscal year 2026
  snapshot for the demo facilities' cities, then the standard rate ($110 lodging, $68 M&IE).

## 3. Overtime rule (per assignment)

The rule is chosen per assignment. A new assignment starts with the default for its facility's state
(a `state_overtime_default` row, else the built-in default below), and every later change needs a
reason and is kept in the assignment's history. The engine reads every rule from one definition
(`OvertimeRuleDefinition`), so the Pay rules page, the thresholds below and the worked examples
cannot disagree with the calculation.

| Rule | Where it starts by default | Behaviour |
|---|---|---|
| `None` | Never; chosen for 1099 locums | Every `Regular` shift minute is a regular-class minute. |
| `Weekly40` | Every state without a rule of its own | Federal. The first 2,400 regular minutes in the week are regular-class, every minute after is overtime-class. A shift that crosses the 2,400 mark is split at that minute. |
| `CaliforniaDaily` | CA | Per local date: minutes 1-480 regular, 481-720 overtime, beyond 720 double time. The first 8 hours of the seventh consecutive day are overtime, the rest double time. Then, over what is still regular, minutes past 2,400 in the week are overtime. |
| `AlaskaDaily` | AK | Per local date: minutes beyond 480 are overtime, with no double time. Then minutes past 2,400 in the week, over what is still regular, are overtime. |
| `ColoradoDaily` | CO | Per local date: minutes beyond 720 are overtime. Then any minute beyond 720 of an unbroken run of shifts is overtime. Then minutes past 2,400 in the week, over what is still regular, are overtime. |
| `NevadaDaily` | NV | Where the regular pay rate is under 1.5 times the Nevada minimum wage in force on the week's first day: per local date, minutes beyond 480 are overtime. Otherwise, and in every case after that, minutes past 2,400 in the week are overtime. |
| `EightEighty` | Never; chosen for hospitals that have the agreement | Per local date: minutes beyond 480 are overtime. Then regular minutes past 4,800 in a 14-day period are overtime. The period is two facility weeks and starts on the date set on the assignment. |

How the layers combine, for every rule:

- Each regular paid minute is classified once, in the order the rule lists its layers: the daily
  bands (and the seventh day) first, then the consecutive-run rule, then the weekly or 14-day
  threshold on the minutes that are still regular-class. A minute is never overtime twice.
- A date is "worked" if it has at least one `Regular` paid minute. The seventh-day rule applies only
  when all seven dates of the timesheet week are worked.
- A run (Colorado) is shifts where each starts at or before the previous one ends. Any gap, however
  short, ends the run. On-call and call-back time are not regular shifts and never join a run.
- The Nevada minimum wage comes from the `overtime_wage_setting` table (key `NevadaMinimumWage`,
  the row in force on the week's first day; the earliest row when none is early enough). With no
  row the built-in schedule applies: $12.00 from 2024-07-01. Calculation fails with a clear message
  when there is neither.
- The 14-day period (8/80) must start on the first day of a facility week. The second week of a
  period starts with the regular minutes of the first week as they stand when the second week is
  calculated. The first week counts as zero when it has no timesheet.
- The overtime and double-time rates are the rate card's lines, derived at 1.5 and 2 times Regular
  when the card has none.

When a rule changes: calculated lines exist only from approval, so a Draft, Submitted or Rejected
timesheet is calculated with the new rule when it is approved. An Approved or later timesheet keeps
its lines until a correction (section 6) recalculates it.

Sources the thresholds were written from:

- California: Labor Code section 510 and the IWC wage order summary (https://www.dir.ca.gov/iwc/Summary2000.pdf).
- Alaska: AS 23.10.060 (https://law.justia.com/codes/alaska/title-23/chapter-10/article-3/section-23-10-060).
- Colorado: COMPS Order, 7 CCR 1103-1 rule 4 (https://www.law.cornell.edu/regulations/colorado/7-CCR-1103-1-4) and the 2026 CDLE poster.
- Nevada: NRS 608.018 and the Labor Commissioner's annual bulletin (https://labor.nv.gov/uploadedFiles/labornvgov/content/Employer/26.06.29%20Annual%20Bulletin%20-%20Daily%20Overtime.pdf).
- Federal weekly rule and the 8/80 option for hospitals: DOL Fact Sheet 54 (https://www.dol.gov/whd/regs/compliance/whdfs54.htm).

## 4. Holiday

A `Regular` shift whose start local date is in the facility's holiday calendar is **holiday-eligible**.
Each of its minutes is classified by section 3 first, then paid at the **higher** of its class rate
and the holiday rate (pay and bill compared separately):

| Class | Holiday-eligible minute paid at |
|---|---|
| regular | Holiday rate |
| overtime | max(overtime rate, holiday rate) |
| double-time | max(double-time rate, holiday rate) |

If the card has no `Holiday` line, holiday-eligibility changes nothing. The line's rate type stays
the class rate type unless the holiday rate won, in which case the line's rate type is `Holiday`.

## 5. Output lines

Minutes that share a rate type **and** the same pay rate and bill rate become one line. A rate change
mid-week therefore yields two `Regular` lines. Each line holds:

- `rate_type`, `minutes` (hourly types) or `units` (flat types and stipends), `pay_rate`, `bill_rate`
- `pay_amount = round(minutes * pay_rate / 60)`, `bill_amount = round(minutes * bill_rate / 60)`
  (flat types: `units * rate`)
- Rounding: 2 decimal places, **half away from zero**, per line, on the unrounded product
  (PLAN.md D8). Totals are the sum of rounded lines, never a re-rounded sum.

Lines are ordered by rate type (Regular, Overtime, DoubleTime, Holiday, OnCall, CallBack, FlatShift, FlatDay, MealsStipend, HousingStipend, PerDiem), and
within a type by first appearance in the week, so the output is the same on every run.

A derived overtime or double-time rate (the card has no such line) is the regular rate times 1.5 or 2.0, rounded to
two decimal places half away from zero, before any amount is computed.

The holiday rate "wins" (the line is typed `Holiday`) when it is strictly higher than the class rate in pay or in bill;
each of pay and bill then takes the higher of the two. If neither is higher the class rate type stays.

The engine is deterministic and re-runs on every approval, replacing the timesheet's lines.

## 6. Corrections and invoiced time (PLAN.md D7)

Approved time is never edited. A correction is a new `shift_entry` with `adjusts_entry_id` pointing
at the entry it replaces (or `is_void` when it only removes it), plus a reason, and it goes through
approval again. The **effective** entries of a timesheet are those not replaced by an approved
adjustment. The engine always runs over the effective entries.

If the timesheet is already `Invoiced` (or its payroll batch is exported), the corrected calculation
is compared with what was invoiced, line key by line key (rate type, pay rate, bill rate). Each
non-zero difference becomes a **credit** (negative) or **debit** (positive) line on the **next**
invoice for that facility, and the next payroll batch for the clinician. The locked invoice is never
changed. See example 13.

## 7. Worked examples

All examples use this rate card unless stated. Pay / bill, USD per hour (flat rates per unit):

| Rate type | Pay | Bill |
|---|---|---|
| Regular | 50.00 | 65.00 |
| Overtime | 75.00 | 97.50 |
| DoubleTime | 100.00 | 130.00 |
| Holiday | 80.00 | 104.00 |
| OnCall | 10.00 | 15.00 |
| CallBack | 90.00 | 120.00 |
| FlatShift | 700.00 | 900.00 |

Facility zone `America/Chicago`, week starts Monday, unless stated. "8h" means 8 paid hours
(480 minutes) after any unpaid break.

### Example 1. None, standard week
Mon-Fri, 8h each, rule `None`. 40h regular.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- **Total pay 2,000.00, bill 2,600.00.**

### Example 2. None, 60-hour week (no overtime for 1099)
Mon-Sat, 10h each, rule `None`. 60h regular.
- Regular 3,600 min: pay 3,000.00, bill 3,900.00.
- **Total pay 3,000.00, bill 3,900.00.**

### Example 3. Weekly40, shift split at the threshold
Mon-Fri, 9h each (45h), rule `Weekly40`. Running total after Thursday is 36h, so Friday splits:
4h regular (to reach 40) and 5h overtime.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 300 min: pay 375.00, bill 487.50.
- **Total pay 2,375.00, bill 3,087.50.**

### Example 4. CaliforniaDaily, long day
One shift, Wednesday, 14h, rule `CaliforniaDaily`. 8h regular, 4h overtime, 2h double-time.
- Regular 480 min: pay 400.00, bill 520.00.
- Overtime 240 min: pay 300.00, bill 390.00.
- DoubleTime 120 min: pay 200.00, bill 260.00.
- **Total pay 900.00, bill 1,170.00.**

### Example 5. CaliforniaDaily, seventh consecutive day (8h)
Mon-Sun, 8h each, rule `CaliforniaDaily`. Days 1-6 are regular-class by the daily bands and day 7
(Sunday) is all overtime-class. That leaves 48 regular-class hours, and the weekly 40 moves the last 8 to overtime.
- Regular 2,400 min (40h): pay 2,000.00, bill 2,600.00.
- Overtime 960 min (16h): pay 1,200.00, bill 1,560.00.
- **Total pay 3,200.00, bill 4,160.00.**

### Example 6. CaliforniaDaily, seventh day with 10h
As example 5 but Sunday is 10h: first 8h overtime-class, last 2h double-time-class.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 960 min: pay 1,200.00, bill 1,560.00.
- DoubleTime 120 min: pay 200.00, bill 260.00.
- **Total pay 3,400.00, bill 4,420.00.**

### Example 7. Holiday
Facility holiday on Thu 2026-11-26. Rule `None`. Mon 8h regular; Thu 8h (holiday-eligible).
- Regular 480 min: pay 400.00, bill 520.00.
- Holiday 480 min: pay 640.00, bill 832.00.
- **Total pay 1,040.00, bill 1,352.00.**

### Example 8. Holiday on overtime (higher rate wins)
Holiday on Friday. Rule `Weekly40`. Mon-Thu 10h each (40h), Friday 8h holiday-eligible. All Friday
minutes are overtime-class; holiday 80.00 / 104.00 beats overtime 75.00 / 97.50.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Holiday 480 min: pay 640.00, bill 832.00.
- **Total pay 2,640.00, bill 3,432.00.**

### Example 9. Holiday on double-time (double-time wins)
Holiday on Wednesday. Rule `CaliforniaDaily`. One shift Wednesday, 14h: 8h regular-class, 4h
overtime-class, 2h double-time-class.
- DoubleTime 120 min (100.00 beats 80.00; bill 130.00 beats 104.00): pay 200.00, bill 260.00.
- Holiday 720 min (8h + 4h; both holiday rates beat regular/overtime): pay 960.00, bill 1,248.00.
- Both holiday-won classes share one rate pair (80.00 / 104.00), so they merge into one line.
- **Total pay 1,160.00, bill 1,508.00.**

### Example 10. On-call, call-back, flat: excluded from overtime
Rule `Weekly40`. Mon-Fri 8h `Regular` (40h). Saturday: 12h `OnCall`, 2h `CallBack`. One `FlatShift`
on Sunday.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- OnCall 720 min: pay 120.00, bill 180.00.
- CallBack 120 min: pay 180.00, bill 240.00.
- FlatShift 1 unit: pay 700.00, bill 900.00.
- No overtime: the Saturday and Sunday work is outside the threshold.
- **Total pay 3,000.00, bill 3,920.00.**

### Example 11. Overnight shift across the week boundary
Sunday 2026-10-11 19:00 to Monday 2026-10-12 07:00 (no break), rule `Weekly40`. The shift starts on
Sunday, so it is filed under the week Mon 2026-10-05 to Sun 2026-10-11 whole. The following week
gets none of it.
- Regular 720 min: pay 600.00, bill 780.00.
- **Total pay 600.00, bill 780.00.**

### Example 12. Daylight-saving changes
Rule `None`, no break, both shifts filed by start date.
- Fall back: Sat 2026-10-31 19:00 CDT to Sun 2026-11-01 07:00 CST is **13h** elapsed (780 min).
  Regular 780 min: pay 650.00, bill 845.00.
- Spring forward: Sat 2026-03-07 19:00 CST to Sun 2026-03-08 07:00 CDT is **11h** elapsed (660 min).
  Regular 660 min: pay 550.00, bill 715.00.

### Example 13. Rate change mid-week
Regular rate is 50.00 / 65.00 through Wed 2026-10-07 and 55.00 / 70.00 from Thu 2026-10-08. Rule
`None`. Mon-Fri 8h each.
- Regular @ 50.00 / 65.00, 1,440 min: pay 1,200.00, bill 1,560.00.
- Regular @ 55.00 / 70.00, 960 min: pay 880.00, bill 1,120.00.
- **Total pay 2,080.00, bill 2,680.00.**

### Example 14. Rounding, half away from zero
A rate card with Regular 10.10 pay / 14.10 bill, rule `None`, one 75-minute shift.
- Pay: 75 x 10.10 / 60 = 12.625 -> **12.63** (half away from zero; banker's rounding would give 12.62).
- Bill: 75 x 14.10 / 60 = 17.625 -> **17.63**.
- The same line reversed in a credit rounds to -12.63 / -17.63.

### Example 15. Correction after invoicing becomes a credit
Mon-Fri 8h, rule `None`, approved and invoiced: Regular 2,400 min, bill 2,600.00, pay 2,000.00.
The clinician corrects Wednesday to 6h. The adjustment replaces the Wednesday entry; the corrected
week is Regular 2,280 min (pay 1,900.00, bill 2,470.00). Difference on key (Regular, 50.00, 65.00):
-120 min.
- **Credit line on the next invoice: -120 min, bill -130.00.** Pay credit on the next payroll
  batch: -100.00. The issued invoice is unchanged.

### Example 16. Correction across the overtime threshold
Rule `Weekly40`, Mon-Fri 9h (45h) invoiced as in example 3 (Regular 2,400 / Overtime 300).
Wednesday corrected to 7h: 43h total. Corrected lines: Regular 2,400 / Overtime 180.
- Difference on (Overtime, 75.00, 97.50): -120 min -> **credit bill -195.00, pay -150.00.**
- Regular unchanged, so no regular line is emitted.

### Example 17. Debit for added time after invoicing
Rule `None`, Mon-Fri 8h invoiced. A forgotten 2h on Saturday is added by an approved adjustment.
- Difference on (Regular, 50.00, 65.00): +120 min -> **debit bill +130.00, pay +100.00** on the
  next invoice and payroll batch.

### Example 18. CaliforniaDaily, weekly overtime after 40
Mon-Sat, 7h each (42h), rule `CaliforniaDaily`. No day passes 8h, so the daily bands add nothing; the weekly rule moves the last 2h to overtime.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 120 min: pay 150.00, bill 195.00.
- **Total pay 2,150.00, bill 2,795.00.**

### Example 19. CaliforniaDaily, daily overtime is not counted again as weekly
Mon-Fri, 10h each (50h), rule `CaliforniaDaily`. Daily: 40h regular and 10h overtime. The weekly rule finds only 40 regular-class hours, so it adds nothing.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 600 min: pay 750.00, bill 975.00.
- **Total pay 2,750.00, bill 3,575.00.**

### Example 20. AlaskaDaily, daily then weekly
Mon-Thu 10h, Fri and Sat 8h (56h), rule `AlaskaDaily`. Daily: 2h overtime on each of four days leaves 48h regular-class; the weekly rule moves 8h more.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 960 min (8h daily + 8h weekly): pay 1,200.00, bill 1,560.00.
- **Total pay 3,200.00, bill 4,160.00.**

### Example 21. AlaskaDaily, a 12h day has no double time
One shift, Wednesday, 12h, rule `AlaskaDaily`.
- Regular 480 min: pay 400.00, bill 520.00.
- Overtime 240 min: pay 300.00, bill 390.00.
- **Total pay 700.00, bill 910.00.**

### Example 22. ColoradoDaily, a 13h day
One shift, Wednesday, 13h, rule `ColoradoDaily`.
- Regular 720 min: pay 600.00, bill 780.00.
- Overtime 60 min: pay 75.00, bill 97.50.
- **Total pay 675.00, bill 877.50.**

### Example 23. ColoradoDaily, a 12h night and an 8h morning
Mon 19:00 for 12h, then Tue 07:00 for 8h, rule `ColoradoDaily`. Each date is under 12h, but the shifts touch, so the run is 20h and the minutes beyond 12 are overtime.
- Regular 720 min: pay 600.00, bill 780.00.
- Overtime 480 min: pay 600.00, bill 780.00.
- **Total pay 1,200.00, bill 1,560.00.**

### Example 24. ColoradoDaily, a break ends the run
Mon 19:00 for 8h (to 03:00), then Tue 04:00 for 8h, rule `ColoradoDaily`. An hour apart, so there are two 8h runs and each date is under 12h.
- Regular 960 min: pay 800.00, bill 1,040.00.
- **Total pay 800.00, bill 1,040.00.**

### Example 25. ColoradoDaily, four 13h days
Mon-Thu 13h (52h), rule `ColoradoDaily`. Daily: 1h overtime a day leaves 48 regular-class hours; the weekly rule moves 8h more.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- Overtime 720 min: pay 900.00, bill 1,170.00.
- **Total pay 2,900.00, bill 3,770.00.**

### Example 26. NevadaDaily, paid under 1.5 times the minimum wage
Mon-Thu 10h, rule `NevadaDaily`, Nevada minimum wage 12.00. Rate card Regular 15.00 / 20.00 (under 18.00), no overtime line, so overtime derives at 22.50 / 30.00. The daily rule applies.
- Regular 1,920 min: pay 480.00, bill 640.00.
- Overtime 480 min: pay 180.00, bill 240.00.
- **Total pay 660.00, bill 880.00.**

### Example 27. NevadaDaily, paid at 1.5 times the minimum wage
As example 26 but Regular is 18.00 / 24.00. 18.00 is not under 1.5 x 12.00, so only the weekly rule applies and 40h is all regular.
- Regular 2,400 min: pay 720.00, bill 960.00.
- **Total pay 720.00, bill 960.00.**

### Example 28. EightEighty, first week of the period
Mon-Sat 10h (60h), rule `EightEighty`, first week of the period. Daily: 2h overtime a day, so 48h regular-class and 12h overtime. 48h is under 80, so the period threshold adds nothing.
- Regular 2,880 min: pay 2,400.00, bill 3,120.00.
- Overtime 720 min: pay 900.00, bill 1,170.00.
- **Total pay 3,300.00, bill 4,290.00.**
- The week's regular-class minutes (2,880) carry into the second week.

### Example 29. EightEighty, second week of the period
The same week as example 28, but second, with 2,880 regular minutes already used. 32h are left before 80.
- Regular 1,920 min: pay 1,600.00, bill 2,080.00.
- Overtime 1,680 min (12h daily + 16h over 80): pay 2,100.00, bill 2,730.00.
- **Total pay 3,700.00, bill 4,810.00.**

### Example 30. MealsStipend per day
Mon-Fri 8h regular and a Sat 12h on-call shift, rule `None`, `MealsStipend` 60.00 / 75.00 per day. Five worked days; the on-call-only Saturday earns no stipend.
- Regular 2,400 min: pay 2,000.00, bill 2,600.00.
- OnCall 720 min: pay 120.00, bill 180.00.
- MealsStipend 5 units: pay 300.00, bill 375.00.
- **Total pay 2,420.00, bill 3,155.00.**

### Example 31. HousingStipend per week
Mon-Wed 8h, rule `None`, `HousingStipend` 700.00 / 875.00 per week, assignment covering the whole week.
- Regular 1,440 min: pay 1,200.00, bill 1,560.00.
- HousingStipend 1 unit: pay 700.00, bill 875.00.
- **Total pay 1,900.00, bill 2,435.00.**

### Example 32. HousingStipend per week, partial first week
As example 31 but the assignment starts on Wednesday and the clinician worked Wed and Thu. The week holds 5 assignment days of 7.
- HousingStipend 5/7 unit: pay 500.00, bill 625.00.

### Example 33. HousingStipend per week, partial last week
As example 31 but the assignment ends on Tuesday and the clinician worked Mon and Tue. 2 assignment days of 7.
- HousingStipend 2/7 unit: pay 200.00, bill 250.00.

### Example 34. PerDiem, rate change mid-week
Mon-Thu 8h, rule `None`. `PerDiem` per day is 150.00 / 190.00 through Tuesday and 170.00 / 210.00 from Wednesday.
- Regular 1,920 min: pay 1,600.00, bill 2,080.00.
- PerDiem 2 units at 150.00 / 190.00: pay 300.00, bill 380.00.
- PerDiem 2 units at 170.00 / 210.00: pay 340.00, bill 420.00.
- **Total pay 2,240.00, bill 2,880.00.**

## 8. Not covered (recorded gaps)

- State rules beyond the presets above. A state with no preset starts on `Weekly40`.
- Alaska: the state rule does not cover a hospital employee who provides medical services; such an
  assignment should be set to `Weekly40`. The default text says so, but the engine does not know who qualifies.
- Nevada: the "24-hour period" is taken as the local date, and the exception for a written 4 x 10
  agreement is not modelled (choose `Weekly40` for those assignments).
- Colorado: any gap ends a run of consecutive hours. The nuance for a 30-minute meal period
  inside a long shift is not modelled.
- Regular-rate additions (stipends, shift differentials) do not change the overtime rate; overtime
  is the rate card's overtime line.
- 8/80: the written agreement a hospital needs with each employee is not tracked, and correcting
  the first week after the second week was approved shows in the second week only when it is next calculated.
- On-call and call-back time never counts toward a run of consecutive hours.
- Meal and rest-break premiums, split-shift premiums, travel-time rules.
- Call-back minimums and on-call conversion to worked time.
- Guaranteed hours per week.
- Whether a clinician qualifies for tax-free allowances (a tax home away from which they travel).
  The engine pays the stipends on the rate card and marks them non-taxable; the eligibility
  decision belongs to the agency and the payroll provider.
- A stipend on a day with no worked shift, and a stipend that stops mid-week when the assignment's
  rate card changes unit (the unit in force on the first worked day applies for the week).
- Currency other than USD.
