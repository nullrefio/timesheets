namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where a timesheet sits in the week's approval workflow. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum TimesheetStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Draft")]
    [Description("Being filled in by the clinician; entries can be added, edited and deleted.")]
    Draft = 1,

    [Display(Name = "Submitted")]
    [Description("Sent by the clinician and waiting for the facility approver.")]
    Submitted = 2,

    [Display(Name = "Approved")]
    [Description("Approved by the facility; entries are locked and time is ready to invoice and export.")]
    Approved = 3,

    [Display(Name = "Rejected")]
    [Description("Sent back by the approver with a reason; the clinician can fix and resubmit.")]
    Rejected = 4,

    [Display(Name = "Invoiced")]
    [Description("Included on an issued invoice; locked until that invoice is voided.")]
    Invoiced = 5,
}
