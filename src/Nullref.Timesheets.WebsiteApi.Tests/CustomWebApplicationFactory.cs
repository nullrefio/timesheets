using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NodaTime;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Entity;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>
/// Boots the real <c>Program</c> with an in-memory database per factory instance and recurring jobs off. Settings the host
/// insists on (a signing key, a connection string) are supplied here so no secret lives in a file.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "test-signing-key-test-signing-key-0123456789";
    public const string Password = "Correct-horse-1";

    private readonly string _databaseName = "ts-" + Guid.NewGuid().ToString("N");
    private readonly Dictionary<string, string?> _extraSettings;

    public CustomWebApplicationFactory()
        : this(null)
    {
    }

    internal CustomWebApplicationFactory(Dictionary<string, string?>? extraSettings)
    {
        _extraSettings = extraSettings ?? [];
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Host=unused;Database=unused",
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:SigningKey"] = SigningKey,
            ["RecurringJobs:Enabled"] = "false",
        };
        foreach (var pair in _extraSettings)
            settings[pair.Key] = pair.Value;

        foreach (var pair in settings)
            builder.UseSetting(pair.Key, pair.Value);

        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings));

        builder.ConfigureServices(services =>
        {
            // Swap PostgreSQL for the in-memory provider: remove every registration the real AddDbContext made.
            services.RemoveAll<DbContextOptions<DataContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<DataContext>>();
            services.AddDbContext<DataContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    /// <summary>Creates an account and returns a client that carries its bearer token.</summary>
    public async Task<(HttpClient Client, AppUser User)> CreateClientFor(UserRoleConstants role, string? email = null)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();

        var user = new AppUser
        {
            Email = email ?? $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@example.com",
            DisplayName = role.ToString(),
            Role = role,
            IsActive = true,
            PasswordHash = PasswordHasher.Hash(Password),
        };
        context.AppUser.Add(user);
        await context.SaveChangesAsync();

        var (token, _) = tokens.Create(user.Id, user.Email, role, user.SecurityStamp, DateTime.UtcNow);

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, user);
    }
}
