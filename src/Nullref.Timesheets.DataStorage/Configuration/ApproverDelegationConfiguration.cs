namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ApproverDelegationConfiguration : IEntityTypeConfiguration<ApproverDelegation>
{
    public void Configure(EntityTypeBuilder<ApproverDelegation> builder)
    {
        builder.HasOne(x => x.FromUser)
               .WithMany()
               .HasForeignKey(x => x.FromUserId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ToUser)
               .WithMany()
               .HasForeignKey(x => x.ToUserId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Facility)
               .WithMany()
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
