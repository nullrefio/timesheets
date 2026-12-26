namespace Nullref.Timesheets.DataStorage.Configuration;

internal class ApprovalLinkConfiguration : IEntityTypeConfiguration<ApprovalLink>
{
    public void Configure(EntityTypeBuilder<ApprovalLink> builder)
    {
        builder.HasOne(x => x.Timesheet)
               .WithMany(x => x.ApprovalLinkList)
               .HasForeignKey(x => x.TimesheetId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        // Unique indexes are declared fluently, with the matching [Indexed] kept for the name and column order:
        // IndexedAttribute(isUnique: true) in Nullref.EFCore.Extensions 2026.922.700 builds a NON-unique index
        // (standards.md section 3 exception). Revisit when the package is fixed.
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.ShortCode).IsUnique();
    }
}
