using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Utilities;

/// <summary>Distance and geofence arithmetic for clock punches.</summary>
public static class ClockRules
{
    /// <summary>A session still open after this many hours earns a reminder text.</summary>
    public const int ForgottenClockOutHours = 14;

    /// <summary>A shift row that started this long ago with no punch earns a reminder.</summary>
    public const int MissedClockInMinutes = 30;

    private const double EarthRadiusMeters = 6_371_000d;

    /// <summary>Great-circle distance in meters (haversine).</summary>
    public static double DistanceMeters(double latitudeA, double longitudeA, double latitudeB, double longitudeB)
    {
        static double Rad(double degrees) => degrees * Math.PI / 180d;

        var dLat = Rad(latitudeB - latitudeA);
        var dLon = Rad(longitudeB - longitudeA);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(Rad(latitudeA)) * Math.Cos(Rad(latitudeB)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1d, Math.Sqrt(h)));
    }

    /// <summary>
    /// Compares a reported position with the facility's fence. No position is "not shared"; a facility with no coordinates is "no geofence";
    /// otherwise inside when the distance is within the fence. A punch outside the fence is allowed, only flagged.
    /// </summary>
    public static (ClockLocationConstants Status, int? DistanceMeters) Locate(
        decimal? latitude, decimal? longitude, decimal? facilityLatitude, decimal? facilityLongitude, int geofenceMeters)
    {
        if (latitude is null || longitude is null)
            return (ClockLocationConstants.NotShared, null);

        if (facilityLatitude is null || facilityLongitude is null)
            return (ClockLocationConstants.NoGeofence, null);

        var distance = (int)Math.Round(DistanceMeters((double)latitude, (double)longitude, (double)facilityLatitude, (double)facilityLongitude));
        return (distance <= geofenceMeters ? ClockLocationConstants.Inside : ClockLocationConstants.Outside, distance);
    }

    public static ClockPunchModel ToModel(DbEntity.ClockPunch item, DateTimeZone zone) => new()
    {
        ClockPunchId = item.Id,
        AssignmentId = item.AssignmentId,
        Kind = item.Kind,
        PunchedUtc = item.PunchTimestamp.ToLocalDateTime(),
        PunchedLocal = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(item.PunchTimestamp), zone),
        Latitude = item.Latitude,
        Longitude = item.Longitude,
        AccuracyMeters = item.AccuracyMeters,
        LocationStatus = item.LocationStatus,
        DistanceMeters = item.DistanceMeters,
        OutsideFence = item.LocationStatus == ClockLocationConstants.Outside,
        ShiftEntryId = item.ShiftEntryId,
    };
}
