namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

/// <summary>The one place that decides when an invoice counts as paid.</summary>
public static class InvoicePayments
{
    /// <summary>
    /// Sets <c>PaidAmount</c> and moves an Issued invoice to Paid once the payments cover its total, or a Paid one back to Issued when they no longer do.
    /// </summary>
    public static void Apply(DbEntity.Invoice invoice, decimal paidAmount, DateTime now)
    {
        invoice.PaidAmount = paidAmount;

        if (invoice.Status == InvoiceStatusConstants.Issued && paidAmount >= invoice.Total)
        {
            invoice.Status = InvoiceStatusConstants.Paid;
            invoice.PaidTimestamp = now;
        }
        else if (invoice.Status == InvoiceStatusConstants.Paid && paidAmount < invoice.Total)
        {
            invoice.Status = InvoiceStatusConstants.Issued;
            invoice.PaidTimestamp = null;
        }
    }
}
