namespace Nullref.Timesheets.WebsiteApi.Middleware;

/// <summary>
/// Keeps private link tokens out of logs. An approval token, an invitation, a password-reset or a sign-in token in the URL is a bearer
/// credential; the request log, the exception log and the access log all see the path, so they see this instead.
/// </summary>
public static class PathRedactor
{
    private static readonly string[] s_markers = ["/approval-link/", "/auth/invite/", "/auth/password-reset/", "/auth/sign-in-link/"];

    public static string Redact(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        foreach (var marker in s_markers)
        {
            var index = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                continue;

            var start = index + marker.Length;
            var end = path.IndexOf('/', start);
            return path[..start] + "{token}" + (end < 0 ? string.Empty : path[end..]);
        }

        return path;
    }
}
