namespace Nullref.Timesheets.DataStorage.Configuration;

internal class AssignmentRuleChangeConfiguration : IEntityTypeConfiguration<AssignmentRuleChange>
{
    public void Configure(EntityTypeBuilder<AssignmentRuleChange> builder)
    {
        builder.HasOne(x => x.Assignment)
               .WithMany(x => x.RuleChangeList)
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
