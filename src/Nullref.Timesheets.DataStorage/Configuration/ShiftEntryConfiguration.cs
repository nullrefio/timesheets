namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ShiftEntryConfiguration : IEntityTypeConfiguration<ShiftEntry>
{
    public void Configure(EntityTypeBuilder<ShiftEntry> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.ShiftEntryList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AdjustsEntry)
               .WithMany(x => x.AdjustmentList)
               .HasForeignKey(x => x.AdjustsEntryId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
