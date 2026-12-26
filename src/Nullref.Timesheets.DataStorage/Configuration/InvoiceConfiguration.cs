namespace Nullref.Timesheets.DataStorage.Configuration;

internal class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany(x => x.InvoiceList)
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);


        // Fluent HasIndex is allowed for a filtered index (standards.md section 3 exception (a)): invoice
        // numbers are unique among issued invoices, and drafts have none.
        builder.HasIndex(x => x.InvoiceNumber)
               .IsUnique()
               .HasFilter("invoice_number IS NOT NULL");

    }
}
