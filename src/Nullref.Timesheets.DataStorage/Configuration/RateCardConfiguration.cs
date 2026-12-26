namespace Nullref.Timesheets.DataStorage.Configuration;

internal class RateCardConfiguration : IEntityTypeConfiguration<RateCard>
{
    public void Configure(EntityTypeBuilder<RateCard> builder)
    {
        builder.HasOne(x => x.Assignment)
               .WithMany(x => x.RateCardList)
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
