namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The provider's code for a kind of pay (a rate type or an expense type). A row replaces the built-in code for that key
/// (<c>PayrollExportDefaults</c> in the service layer); a key with no row uses the built-in one.
/// </summary>
public class PayrollCodeMap : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Key = 40;
        public const int Code = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>For example <c>Rate:Holiday</c> or <c>Expense:Mileage</c>. Unique.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Key)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Null means "no code": a layout that needs one for a line refuses to export and names the key.</summary>
    [MaxLength(MaxLengthValues.Code)]
    public string? Code { get; set; }
}
