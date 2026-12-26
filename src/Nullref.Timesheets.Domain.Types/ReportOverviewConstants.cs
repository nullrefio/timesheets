using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// A stage where billable work can sit on the overview's revenue-at-risk card. Stored nowhere (the report is computed on request), but it travels as a name,
/// so append new members and never rename or reuse one.
/// </summary>
public enum ReportRiskStageConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Draft past week end")]
    [Description("Timesheets still in draft after their week ended.")]
    DraftPastWeekEnd = 1,

    [Display(Name = "Submitted over 2 days")]
    [Description("Timesheets waiting more than two days for the facility to approve.")]
    SubmittedOverTwoDays = 2,

    [Display(Name = "Rejected")]
    [Description("Timesheets the facility rejected and the clinician has not resubmitted.")]
    Rejected = 3,

    [Display(Name = "Approved, not invoiced")]
    [Description("Approved timesheets not yet on an invoice.")]
    ApprovedNotInvoiced = 4,

    [Display(Name = "Overdue")]
    [Description("The unpaid part of issued invoices past their due date.")]
    Overdue = 5,
}

/// <summary>One step of the shift-to-cash path measured on the cycle-time card. Append only.</summary>
public enum ReportCycleStepConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Shift end to submitted")]
    ShiftEndToSubmitted = 1,

    [Display(Name = "Submitted to approved")]
    SubmittedToApproved = 2,

    [Display(Name = "Approved to invoiced")]
    ApprovedToInvoiced = 3,

    [Display(Name = "Invoiced to paid")]
    InvoicedToPaid = 4,
}

/// <summary>Why a facility's overtime may be costing margin. Append only.</summary>
public enum ReportOvertimeLeakConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Overtime paid but not billed")]
    [Description("An active assignment's rate card pays an overtime rate but has no overtime bill rate.")]
    NoBillRate = 1,

    [Display(Name = "Bill multiplier below pay multiplier")]
    [Description("The overtime bill rate is a smaller multiple of the regular bill rate than the overtime pay rate is of the regular pay rate.")]
    BillMultiplierBelowPay = 2,
}
