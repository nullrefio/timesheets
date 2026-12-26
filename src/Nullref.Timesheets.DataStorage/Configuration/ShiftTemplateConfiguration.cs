namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ShiftTemplateConfiguration : IEntityTypeConfiguration<ShiftTemplate>
{
    public void Configure(EntityTypeBuilder<ShiftTemplate> builder)
    {
        builder.HasOne(x => x.Assignment)
               .WithMany(x => x.ShiftTemplateList)
               .HasForeignKey(x => x.AssignmentId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: ContextBase forces Restrict on every FK anyway; templates are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);
    }
}
