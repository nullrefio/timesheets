/** What the visitor typed. Every field is a figure the visitor can change; the page starts from an example set. */
export interface RoiInputs {
  clinicians: number
  timesheetsPerClinicianPerWeek: number
  minutesPerTimesheetToday: number
  minutesPerTimesheetTarget: number
  daysToInvoiceToday: number
  daysToInvoiceTarget: number
  billedPerClinicianPerWeek: number
}

export interface RoiResult {
  timesheetsPerWeek: number
  hoursSavedPerWeek: number
  hoursSavedPerYear: number
  /** Cash that arrives earlier, once: a week's billing is invoiced this many days sooner. */
  cashBroughtForward: number
}

/**
 * hours saved per week = clinicians x timesheets each x (minutes today - minutes target) / 60
 * cash brought forward = clinicians x billed each per week x (days today - days target) / 7
 * A target that is not better than today saves nothing; it never goes negative.
 */
export function roi(i: RoiInputs): RoiResult {
  const timesheetsPerWeek = i.clinicians * i.timesheetsPerClinicianPerWeek
  const hoursSavedPerWeek =
    (timesheetsPerWeek * Math.max(0, i.minutesPerTimesheetToday - i.minutesPerTimesheetTarget)) / 60
  const cashBroughtForward =
    (i.clinicians *
      i.billedPerClinicianPerWeek *
      Math.max(0, i.daysToInvoiceToday - i.daysToInvoiceTarget)) /
    7
  return {
    timesheetsPerWeek,
    hoursSavedPerWeek,
    hoursSavedPerYear: hoursSavedPerWeek * 52,
    cashBroughtForward,
  }
}
