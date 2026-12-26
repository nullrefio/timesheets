namespace Nullref.Timesheets.DataStorage.Configuration;

internal class FacilityBillingContactConfiguration : IEntityTypeConfiguration<FacilityBillingContact>
{
    public void Configure(EntityTypeBuilder<FacilityBillingContact> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany(x => x.FacilityBillingContactList)
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
