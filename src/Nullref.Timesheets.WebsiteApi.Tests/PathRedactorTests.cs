using Nullref.Timesheets.WebsiteApi.Middleware;

namespace Nullref.Timesheets.WebsiteApi.Tests;

public class PathRedactorTests
{
    [Theory]
    [InlineData("/api/v1/approval-link/abc123", "/api/v1/approval-link/{token}")]
    [InlineData("/api/v1/approval-link/abc123/approve", "/api/v1/approval-link/{token}/approve")]
    [InlineData("/api/v1/APPROVAL-LINK/abc123/reject", "/api/v1/APPROVAL-LINK/{token}/reject")]
    [InlineData("/api/v1/auth/invite/abc123", "/api/v1/auth/invite/{token}")]
    [InlineData("/api/v1/auth/password-reset/abc123", "/api/v1/auth/password-reset/{token}")]
    [InlineData("/api/v1/auth/sign-in-link/abc123", "/api/v1/auth/sign-in-link/{token}")]
    [InlineData("/api/v1/auth/password-reset", "/api/v1/auth/password-reset")]
    [InlineData("/api/v1/timesheet/123", "/api/v1/timesheet/123")]
    [InlineData("", "")]
    public void Redact_HidesOnlyTheToken(string path, string expected)
        => Assert.Equal(expected, PathRedactor.Redact(path));

    [Fact]
    public void Redact_Null_IsEmpty() => Assert.Equal(string.Empty, PathRedactor.Redact(null));
}
