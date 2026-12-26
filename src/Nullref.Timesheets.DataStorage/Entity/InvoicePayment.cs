namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Money received against an invoice. The payments of an invoice add up to its <c>PaidAmount</c>; the invoice is Paid once they cover its total.
/// A manual payment can be deleted if it was entered wrongly; a payment reported by the payment provider cannot.
/// </summary>
public class InvoicePayment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Reference = 200;
        public const int ProviderPaymentId = 100;
        public const int RecordedByName = 200;
        public const int ExternalId = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid InvoiceId { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal Amount { get; set; }

    /// <summary>The day the money arrived. Days sales outstanding is worked out from these dates.</summary>
    [Required]
    public DateOnly ReceivedDate { get; set; }

    [Required]
    [EnumConstraint(typeof(InvoicePaymentMethodConstants))]
    public InvoicePaymentMethodConstants Method { get; set; } = InvoicePaymentMethodConstants.Check;

    [Required]
    [EnumConstraint(typeof(InvoicePaymentSourceConstants))]
    public InvoicePaymentSourceConstants Source { get; set; } = InvoicePaymentSourceConstants.Manual;

    /// <summary>A check number, ACH trace or wire reference.</summary>
    [MaxLength(MaxLengthValues.Reference)]
    public string? Reference { get; set; }

    /// <summary>The provider's id for the payment; unique, so a repeated webhook is recorded once.</summary>
    [MaxLength(MaxLengthValues.ProviderPaymentId)]
    public string? ProviderPaymentId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.RecordedByName)]
    public string RecordedByName { get; set; } = string.Empty;

    /// <summary>The payment's id in the accounting system once it has been synced.</summary>
    [MaxLength(MaxLengthValues.ExternalId)]
    public string? AccountingExternalId { get; set; }

    // Navigation properties
    public virtual Invoice Invoice { get; set; }
}
