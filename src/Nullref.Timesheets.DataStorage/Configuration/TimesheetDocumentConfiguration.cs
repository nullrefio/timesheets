namespace Nullref.Timesheets.DataStorage.Configuration;

internal class TimesheetDocumentConfiguration : IEntityTypeConfiguration<TimesheetDocument>
{
    public void Configure(EntityTypeBuilder<TimesheetDocument> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.DocumentList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
