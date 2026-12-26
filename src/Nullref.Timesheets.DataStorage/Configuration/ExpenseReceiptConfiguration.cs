namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ExpenseReceiptConfiguration : IEntityTypeConfiguration<ExpenseReceipt>
{
    public void Configure(EntityTypeBuilder<ExpenseReceipt> builder)
    {
        builder.HasOne(x => x.Expense)
               .WithMany(x => x.ExpenseReceiptList)
               .HasForeignKey(x => x.ExpenseId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
