namespace Nullref.Timesheets.DataStorage.Configuration;

internal class CredentialRequirementConfiguration : IEntityTypeConfiguration<CredentialRequirement>
{
    public void Configure(EntityTypeBuilder<CredentialRequirement> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany(x => x.CredentialRequirementList)
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Assignment)
               .WithMany(x => x.CredentialRequirementList)
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CredentialType)
               .WithMany(x => x.CredentialRequirementList)
               .HasForeignKey(x => x.CredentialTypeId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        // One row per type per facility, and per type per assignment (nulls never collide, so each scope is checked by its own column).
        builder.HasIndex(x => new { x.FacilityId, x.CredentialTypeId }).IsUnique();
        builder.HasIndex(x => new { x.AssignmentId, x.CredentialTypeId }).IsUnique();
    }
}
