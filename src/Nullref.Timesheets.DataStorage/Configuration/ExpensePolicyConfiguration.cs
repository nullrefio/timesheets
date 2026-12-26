namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ExpensePolicyConfiguration : IEntityTypeConfiguration<ExpensePolicy>
{
    public void Configure(EntityTypeBuilder<ExpensePolicy> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany(x => x.ExpensePolicyList)
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.FacilityId, x.ExpenseType }).IsUnique();
    }
}
