namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Invoice</c> configuration section: the agency details printed on every invoice PDF.
/// The defaults are placeholders so a fresh checkout renders; set real values per deployment.
/// </summary>
public class InvoiceSettings
{
    public string AgencyName { get; set; } = "Your Agency Name";

    /// <summary>One line per entry, printed under the agency name.</summary>
    public List<string> AgencyAddressLines { get; set; } = ["Street address", "City, ST 00000"];

    /// <summary>Where payment goes, printed at the foot of the invoice.</summary>
    /// <summary>The agency's own time zone (IANA id). Jobs that speak to the staff at a local time, such as the Monday digest, follow it.</summary>
    public string TimeZoneId { get; set; } = "America/Los_Angeles";

    public string RemitTo { get; set; } = "Remit payment to the address above, quoting the invoice number.";
}
