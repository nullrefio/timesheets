namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What an audit entry is about. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new members, never
/// renumber or reuse.
/// </summary>
public enum AuditEntityKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Timesheet")]
    [Description("A weekly timesheet.")]
    Timesheet = 1,

    [Display(Name = "Invoice")]
    [Description("A facility invoice.")]
    Invoice = 2,

    [Display(Name = "Assignment")]
    [Description("A clinician's placement at a facility.")]
    Assignment = 3,

    [Display(Name = "Rate card")]
    [Description("The pay and bill rates of an assignment.")]
    RateCard = 4,

    [Display(Name = "Payroll batch")]
    [Description("A payroll batch.")]
    PayrollBatch = 5,

    [Display(Name = "User")]
    [Description("A staff or clinician sign-in account.")]
    User = 6,

    [Display(Name = "Facility")]
    [Description("A facility.")]
    Facility = 7,
}

/// <summary>
/// The kind of change an <c>audit_event</c> row records. Stored as its underlying <c>int</c>; append only.
/// </summary>
public enum AuditActionConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Rate card added")]
    [Description("A rate card was added to an assignment.")]
    RateCardCreated = 1,

    [Display(Name = "Rate card changed")]
    [Description("A rate card's name, dates or rates were changed.")]
    RateCardChanged = 2,

    [Display(Name = "Rate card deleted")]
    [Description("A rate card was deleted.")]
    RateCardDeleted = 3,

    [Display(Name = "Invoice issued")]
    [Description("An invoice was given its number and locked.")]
    InvoiceIssued = 4,

    [Display(Name = "Invoice voided")]
    [Description("An issued invoice was voided.")]
    InvoiceVoided = 5,

    [Display(Name = "Payroll exported")]
    [Description("A payroll batch was exported and closed.")]
    PayrollExported = 6,

    [Display(Name = "User added")]
    [Description("An account was created.")]
    UserCreated = 7,

    [Display(Name = "User changed")]
    [Description("An account's name, role or status was changed.")]
    UserChanged = 8,

    [Display(Name = "Account security action")]
    [Description("An invite was sent or revoked, a password reset was sent, or a lock was cleared.")]
    UserSecurityAction = 9,

    [Display(Name = "Assignment changed")]
    [Description("An assignment's dates, status or details were changed.")]
    AssignmentChanged = 10,

    [Display(Name = "Facility changed")]
    [Description("A facility's details or settings were changed.")]
    FacilityChanged = 11,

    [Display(Name = "Payment deleted")]
    [Description("A payment entered by hand was deleted from an invoice.")]
    PaymentDeleted = 12,

    [Display(Name = "Payment recorded")]
    [Description("A payment was entered by hand against an invoice.")]
    PaymentRecorded = 13,
}

/// <summary>
/// Which history an audit-trail item was read from. The trail is a union of tables that already record their own events plus
/// <c>audit_event</c>; this says which one a row came from. Not stored.
/// </summary>
public enum AuditSourceConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Approval")]
    [Description("Submit, approve, reject, correction, invoice lock and credential override events of a timesheet.")]
    Approval = 1,

    [Display(Name = "Signature")]
    [Description("A clinician's or approver's attestation.")]
    Attestation = 2,

    [Display(Name = "Overtime rule")]
    [Description("An assignment's overtime rule being set or changed.")]
    RuleChange = 3,

    [Display(Name = "Payment")]
    [Description("Money recorded against an invoice.")]
    Payment = 4,

    [Display(Name = "Change")]
    [Description("An edit, issue, void or export recorded in the audit log.")]
    Change = 5,
}
