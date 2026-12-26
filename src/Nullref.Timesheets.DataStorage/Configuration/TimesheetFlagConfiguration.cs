namespace Nullref.Timesheets.DataStorage.Configuration;

internal class TimesheetFlagConfiguration : IEntityTypeConfiguration<TimesheetFlag>
{
    public void Configure(EntityTypeBuilder<TimesheetFlag> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.FlagList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        // Unique indexes are declared fluently, with the matching [Indexed] kept for the name and column order (see ApprovalLinkConfiguration).
        builder.HasIndex(x => new { x.TimesheetId, x.Fingerprint }).IsUnique();
    }
}
