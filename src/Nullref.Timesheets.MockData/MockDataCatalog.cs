namespace Nullref.Timesheets.MockData;

/// <summary>The fixed cast: made-up facilities and people. Nothing here is a real organisation or person.</summary>
internal static class MockDataCatalog
{
    public sealed record FacilitySeed(string Name, string City, string State, string PostalCode, string TimeZoneId, DayOfWeekConstants WeekStart, int PaymentTermsDays);

    public static readonly FacilitySeed[] Facilities =
    [
        new("Lakeside Regional Medical Center", "Chicago", "IL", "60601", "America/Chicago", DayOfWeekConstants.Monday, 30),
        new("Prairie Valley Hospital", "Des Moines", "IA", "50309", "America/Chicago", DayOfWeekConstants.Sunday, 45),
        new("Harborview General", "New York", "NY", "10001", "America/New_York", DayOfWeekConstants.Monday, 30),
        new("Beacon Hill Health", "Boston", "MA", "02108", "America/New_York", DayOfWeekConstants.Sunday, 60),
        new("Sunrise Community Hospital", "Los Angeles", "CA", "90012", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Golden Gate Specialty Center", "San Francisco", "CA", "94102", "America/Los_Angeles", DayOfWeekConstants.Monday, 45),
        new("Desert Sky Medical", "Phoenix", "AZ", "85004", "America/Phoenix", DayOfWeekConstants.Monday, 30),
        new("Mile High Clinic", "Denver", "CO", "80202", "America/Denver", DayOfWeekConstants.Sunday, 30),
        new("Pine Ridge Health", "Portland", "OR", "97204", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Bayou Care Center", "New Orleans", "LA", "70112", "America/Chicago", DayOfWeekConstants.Monday, 30),
        // Facilities 11-30 are only used at the Demo scale. They add the states with their own overtime rules (WA, OR, AK, CO, NV, TX, NY, FL ...).
        new("Rainier Peak Hospital", "Seattle", "WA", "98101", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Inland Northwest Medical", "Spokane", "WA", "99201", "America/Los_Angeles", DayOfWeekConstants.Sunday, 45),
        new("Northern Lights Hospital", "Anchorage", "AK", "99501", "America/Anchorage", DayOfWeekConstants.Monday, 30),
        new("Silver State Medical Center", "Las Vegas", "NV", "89101", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Truckee Meadows Health", "Reno", "NV", "89501", "America/Los_Angeles", DayOfWeekConstants.Sunday, 45),
        new("Gulf Coast Regional", "Houston", "TX", "77002", "America/Chicago", DayOfWeekConstants.Monday, 30),
        new("Lone Star Community Hospital", "Dallas", "TX", "75201", "America/Chicago", DayOfWeekConstants.Monday, 45),
        new("Hill Country Medical", "Austin", "TX", "78701", "America/Chicago", DayOfWeekConstants.Sunday, 30),
        new("Biscayne Bay Hospital", "Miami", "FL", "33130", "America/New_York", DayOfWeekConstants.Monday, 30),
        new("Suncoast Health", "Tampa", "FL", "33602", "America/New_York", DayOfWeekConstants.Monday, 60),
        new("Orange Grove Medical", "Orlando", "FL", "32801", "America/New_York", DayOfWeekConstants.Sunday, 30),
        new("Lake Erie General", "Buffalo", "NY", "14202", "America/New_York", DayOfWeekConstants.Monday, 30),
        new("Pikes View Clinic", "Colorado Springs", "CO", "80903", "America/Denver", DayOfWeekConstants.Monday, 45),
        new("Willamette Valley Health", "Eugene", "OR", "97401", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Pacific Crest Medical", "San Diego", "CA", "92101", "America/Los_Angeles", DayOfWeekConstants.Monday, 30),
        new("Peachtree Community Hospital", "Atlanta", "GA", "30303", "America/New_York", DayOfWeekConstants.Monday, 30),
        new("North Star Medical Center", "Minneapolis", "MN", "55401", "America/Chicago", DayOfWeekConstants.Sunday, 30),
        new("Buckeye Regional", "Columbus", "OH", "43215", "America/New_York", DayOfWeekConstants.Monday, 45),
        new("Three Rivers Hospital", "Pittsburgh", "PA", "15222", "America/New_York", DayOfWeekConstants.Monday, 30),
        new("Great Lakes Health", "Detroit", "MI", "48226", "America/Detroit", DayOfWeekConstants.Monday, 30),
    ];

    /// <summary>City centres, so each demo facility has a geofence. Approximate on purpose.</summary>
    public static (decimal Latitude, decimal Longitude) CoordinatesOf(string city) => city switch
    {
        "Chicago" => (41.8858m, -87.6181m), "Des Moines" => (41.5868m, -93.6250m), "New York" => (40.7506m, -73.9972m),
        "Boston" => (42.3577m, -71.0636m), "Los Angeles" => (34.0537m, -118.2428m), "San Francisco" => (37.7793m, -122.4193m),
        "Phoenix" => (33.4484m, -112.0740m), "Denver" => (39.7392m, -104.9903m), "Portland" => (45.5152m, -122.6784m),
        "New Orleans" => (29.9511m, -90.0715m), "Seattle" => (47.6062m, -122.3321m), "Spokane" => (47.6588m, -117.4260m),
        "Anchorage" => (61.2181m, -149.9003m), "Las Vegas" => (36.1716m, -115.1391m), "Reno" => (39.5296m, -119.8138m),
        "Houston" => (29.7604m, -95.3698m), "Dallas" => (32.7767m, -96.7970m), "Austin" => (30.2672m, -97.7431m),
        "Miami" => (25.7743m, -80.1937m), "Tampa" => (27.9506m, -82.4572m), "Orlando" => (28.5383m, -81.3792m),
        "Buffalo" => (42.8864m, -78.8784m), "Colorado Springs" => (38.8339m, -104.8214m), "Eugene" => (44.0521m, -123.0868m),
        "San Diego" => (32.7157m, -117.1611m), "Atlanta" => (33.7490m, -84.3880m), "Minneapolis" => (44.9778m, -93.2650m),
        "Columbus" => (39.9612m, -82.9988m), "Pittsburgh" => (40.4406m, -79.9959m), "Detroit" => (42.3314m, -83.0458m),
        _ => (39.8283m, -98.5795m),
    };

    public static readonly string[] FirstNames =
    [
        "Avery", "Blake", "Cameron", "Dakota", "Emerson", "Finley", "Gray", "Harper", "Indigo", "Jordan", "Kai", "Logan", "Morgan", "Noel",
        "Oakley", "Parker", "Quinn", "Reese", "Sage", "Taylor", "Umber", "Vale", "Wren", "Xan", "Yael", "Zion", "Arden", "Briar",
    ];

    public static readonly string[] LastNames =
    [
        "Ashby", "Bellamy", "Calloway", "Dunmore", "Ellison", "Fairchild", "Garrity", "Hollis", "Ingram", "Jessup", "Kendrick", "Lockhart", "Merrick", "Northcott",
        "Ormsby", "Pemberton", "Quill", "Radcliffe", "Sterling", "Thackeray", "Underhill", "Vance", "Whitlock", "Yarrow", "Zeller", "Abernathy", "Brightwell", "Crowley",
    ];

    public static readonly string[] NurseTitles = ["Locum RN (ICU)", "Locum RN (Med-Surg)", "Travel RN (ED)", "Travel RN (Telemetry)", "Locum Respiratory Therapist", "Travel Physical Therapist", "Locum RN (OR)"];
    public static readonly string[] PhysicianTitles = ["Locum Hospitalist", "Locum Anesthesiologist", "Locum Emergency Physician", "Locum Radiologist"];
    public static readonly string[] Units = ["ICU", "Med-Surg", "ED", "Telemetry", "OR", "PACU", "Radiology"];
}
