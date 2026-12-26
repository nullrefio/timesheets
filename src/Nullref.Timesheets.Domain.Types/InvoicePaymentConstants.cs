namespace Nullref.Timesheets.Domain.Types;

/// <summary>How a facility paid an invoice. Stored as its underlying <c>int</c>: append, never renumber.</summary>
public enum InvoicePaymentMethodConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Check")]
    Check = 1,

    [Display(Name = "ACH")]
    Ach = 2,

    [Display(Name = "Wire")]
    Wire = 3,

    [Display(Name = "Card")]
    Card = 4,

    [Display(Name = "Other")]
    Other = 5,
}

/// <summary>Who recorded a payment.</summary>
public enum InvoicePaymentSourceConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Manual")]
    [Description("Entered by staff.")]
    Manual = 1,

    [Display(Name = "Stripe")]
    [Description("Reported by the card and ACH provider.")]
    Stripe = 2,
}

/// <summary>The file format of an accounting export.</summary>
public enum AccountingExportFormatConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "QuickBooks Online CSV")]
    [Description("Invoices in QuickBooks Online's invoice import columns.")]
    QuickBooksOnlineCsv = 1,

    [Display(Name = "QuickBooks Desktop IIF")]
    [Description("Invoices and payments as an IIF file for QuickBooks Desktop.")]
    QuickBooksDesktopIif = 2,
}
