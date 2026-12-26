namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A receipt file attached to an expense, stored in the database for the proof of concept.
/// </summary>
public class ExpenseReceipt : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FileName = 260;
        public const int ContentType = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ExpenseId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.FileName)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.ContentType)]
    public string ContentType { get; set; } = string.Empty;

    [Required]
    public int SizeBytes { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public byte[] Content { get; set; } = [];

    // Navigation properties
    public virtual Expense Expense { get; set; }
}
