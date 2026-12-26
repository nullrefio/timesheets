namespace Nullref.Timesheets.DataStorage.Configuration;

internal class CalculatedLineConfiguration : IEntityTypeConfiguration<CalculatedLine>
{
    public void Configure(EntityTypeBuilder<CalculatedLine> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.CalculatedLineList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
