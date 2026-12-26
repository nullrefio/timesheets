namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.ExpenseList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AdjustsExpense)
               .WithMany()
               .HasForeignKey(x => x.AdjustsExpenseId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
