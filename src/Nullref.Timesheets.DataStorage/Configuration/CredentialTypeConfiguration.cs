namespace Nullref.Timesheets.DataStorage.Configuration;

internal class CredentialTypeConfiguration : IEntityTypeConfiguration<CredentialType>
{
    public void Configure(EntityTypeBuilder<CredentialType> builder)
    {
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
