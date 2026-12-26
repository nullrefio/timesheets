namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ClinicianCredentialConfiguration : IEntityTypeConfiguration<ClinicianCredential>
{
    public void Configure(EntityTypeBuilder<ClinicianCredential> builder)
    {
        builder.HasOne(x => x.Clinician)
               .WithMany(x => x.ClinicianCredentialList)
               .HasForeignKey(x => x.ClinicianId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CredentialType)
               .WithMany(x => x.ClinicianCredentialList)
               .HasForeignKey(x => x.CredentialTypeId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
