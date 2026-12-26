namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The last invoice number drawn for a calendar year. Incremented inside the issuing transaction under a row lock, so a rolled-back issue gives its number back and numbering has no gaps (a PostgreSQL sequence would not).
/// </summary>
public class InvoiceNumberCounter : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "InvoiceNumberCounterYear", columnIndex: 0, isUnique: true)]
    public int Year { get; set; }

    [Required]
    public int LastNumber { get; set; }

    // Navigation properties
}
