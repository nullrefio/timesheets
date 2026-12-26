namespace Nullref.Timesheets.DataStorage.Configuration;

internal class PayrollBatchLineConfiguration : IEntityTypeConfiguration<PayrollBatchLine>
{
    public void Configure(EntityTypeBuilder<PayrollBatchLine> builder)
    {
        builder.HasOne(x => x.PayrollBatch)
               .WithMany(x => x.PayrollBatchLineList)
               .HasForeignKey(x => x.PayrollBatchId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
