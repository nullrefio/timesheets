namespace Nullref.Timesheets.DataStorage.Configuration;

internal class FacilityApproverConfiguration : IEntityTypeConfiguration<FacilityApprover>
{
    public void Configure(EntityTypeBuilder<FacilityApprover> builder)
    {
        builder.HasOne(x => x.Facility)
               .WithMany(x => x.FacilityApproverList)
               .HasForeignKey(x => x.FacilityId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AppUser)
               .WithMany(x => x.FacilityApproverList)
               .HasForeignKey(x => x.AppUserId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        // Unique indexes are declared fluently, with the matching [Indexed] kept for the name and column order:
        // IndexedAttribute(isUnique: true) in Nullref.EFCore.Extensions 2026.922.700 builds a NON-unique index
        // (standards.md section 3 exception). Revisit when the package is fixed.
        builder.HasIndex(x => new { x.FacilityId, x.AppUserId }).IsUnique();
    }
}
