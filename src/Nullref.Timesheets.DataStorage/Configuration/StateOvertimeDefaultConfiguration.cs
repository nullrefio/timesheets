namespace Nullref.Timesheets.DataStorage.Configuration;

internal class StateOvertimeDefaultConfiguration : IEntityTypeConfiguration<StateOvertimeDefault>
{
    public void Configure(EntityTypeBuilder<StateOvertimeDefault> builder)
    {
        // IndexedAttribute(isUnique: true) builds a NON-unique index in this package version, so the unique index is declared here.
        builder.HasIndex(x => x.State).IsUnique();
    }
}
