namespace Nullref.Timesheets.DataStorage.Configuration;

internal class TimesheetAttestationConfiguration : IEntityTypeConfiguration<TimesheetAttestation>
{
    public void Configure(EntityTypeBuilder<TimesheetAttestation> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.AttestationList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
