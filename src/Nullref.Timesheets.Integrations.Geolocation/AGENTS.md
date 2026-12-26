# AGENTS.md

## What this is

The ZIP-code lookup behind the clock-in geofence (PLAN.md step 34). `ZipCoordinateLookup` implements `IZipCoordinateLookup` (defined in
`Services.Core/Features/Facility/Utilities/FacilityGeocoder.cs`) with the `Nullref.Geolocation.ApiGateway.ApiClient` package: it calls `ILocationClient.ZipAsync`
and returns the centre of the ZIP code, or null.

## Rules

- Registered only when `Geolocation:Enabled` is true and `Geolocation:BaseUrl` is an absolute URL (`AddGeolocationIntegration`). Without it there is no
  `IZipCoordinateLookup`, `FacilityGeocoder` does nothing, and a facility's coordinates are whatever was typed into the facility API.
- The token (`Geolocation__ApiToken`) is sent as a bearer token through `ClientBase.TemplateAuthorization`. Never commit a value.
- The lookup never throws for an API, network or timeout failure: it logs a warning and returns null, so saving a facility never fails because the lookup did.
- Typed coordinates always win: `FacilityGeocoder.Fill` only fills a facility whose latitude and longitude are both empty.
- A ZIP is a coarse place. A tight fence needs the facility's own coordinates.

## Tests

`Nullref.Timesheets.Integrations.Geolocation.Tests` fakes `ILocationClient` (Moq). No test reaches a live API.
