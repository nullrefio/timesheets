namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ClockPunchConfiguration : IEntityTypeConfiguration<ClockPunch>
{
    public void Configure(EntityTypeBuilder<ClockPunch> builder)
    {
        builder.HasOne(x => x.Assignment)
               .WithMany(x => x.ClockPunchList)
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
