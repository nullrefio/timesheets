using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nullref.Geolocation.ApiGateway.ApiClient;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.Timesheets.Integrations.Geolocation.Tests;

public class ZipCoordinateLookupTests
{
    private static ZipCoordinateLookup Lookup(Mock<ILocationClient> client)
        => new(() => client.Object, NullLogger<ZipCoordinateLookup>.Instance);

    [Fact]
    public async Task Find_ReturnsTheCentreOfTheZip()
    {
        // Arrange
        var client = new Mock<ILocationClient>();
        client.Setup(x => x.ZipAsync("60601")).ReturnsAsync(new ZipInfo { Latitude = 41.88, Longitude = -87.62 });

        // Act
        var point = await Lookup(client).Find("60601");

        // Assert
        Assert.Equal(new GeocodedPoint(41.88, -87.62), point);
    }

    [Fact]
    public async Task Find_WhenTheApiFails_IsNullNotAnError()
    {
        // Arrange
        var client = new Mock<ILocationClient>();
        client.Setup(x => x.ZipAsync(It.IsAny<string>())).ThrowsAsync(new HttpRequestException("down"));

        // Act
        var point = await Lookup(client).Find("60601");

        // Assert
        Assert.Null(point);
    }

    [Fact]
    public async Task Find_ForAnUnknownZip_IsNull()
    {
        // Arrange
        var client = new Mock<ILocationClient>();
        client.Setup(x => x.ZipAsync("00000")).ReturnsAsync(new ZipInfo());

        // Act and Assert
        Assert.Null(await Lookup(client).Find("00000"));
    }

    [Fact]
    public void AddGeolocationIntegration_WhenOff_RegistersNoLookup()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddGeolocationIntegration(new GeolocationSettings());

        // Assert
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(IZipCoordinateLookup));
    }

    [Fact]
    public void AddGeolocationIntegration_WhenConfigured_RegistersTheLookup()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddGeolocationIntegration(new GeolocationSettings { Enabled = true, BaseUrl = "https://geo.example.test" });

        // Assert
        Assert.Contains(services, x => x.ServiceType == typeof(IZipCoordinateLookup));
    }
}
