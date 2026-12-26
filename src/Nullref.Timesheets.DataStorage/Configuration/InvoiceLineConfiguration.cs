namespace Nullref.Timesheets.DataStorage.Configuration;

internal class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.HasOne(x => x.Invoice)
               .WithMany(x => x.InvoiceLineList)
               .HasForeignKey(x => x.InvoiceId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
