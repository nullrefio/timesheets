namespace Nullref.Timesheets.DataStorage.Configuration;

internal class MileageRateConfiguration : IEntityTypeConfiguration<MileageRate>
{
    public void Configure(EntityTypeBuilder<MileageRate> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany()
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Assignment)
               .WithMany()
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
