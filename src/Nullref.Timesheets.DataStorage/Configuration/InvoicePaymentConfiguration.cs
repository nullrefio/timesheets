namespace Nullref.Timesheets.DataStorage.Configuration;

internal class InvoicePaymentConfiguration : IEntityTypeConfiguration<InvoicePayment>
{
    public void Configure(EntityTypeBuilder<InvoicePayment> builder)
    {
        builder.HasOne(x => x.Invoice)
               .WithMany(x => x.InvoicePaymentList)
               .HasForeignKey(x => x.InvoiceId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        // IndexedAttribute(isUnique: true) builds a NON-unique index in this package version, so the unique index is declared here.
        builder.HasIndex(x => x.ProviderPaymentId).IsUnique().HasFilter("provider_payment_id IS NOT NULL");
    }
}
