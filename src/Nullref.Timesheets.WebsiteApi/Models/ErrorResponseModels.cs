namespace Nullref.Timesheets.WebsiteApi.Models;

/// <summary>The body of every error response (ProblemDetails-shaped).</summary>
public class ErrorMessageResponseModel
{
    [Required]
    public int Status { get; set; }

    [Required]
    public string Title { get; set; } = string.Empty;

    /// <summary>A short, safe explanation. Never a stack trace or an internal message on a 500.</summary>
    public string? Detail { get; set; }

    [Required]
    public string TraceId { get; set; } = string.Empty;
}

/// <summary>A 422: the request was well formed but a rule rejected it. Errors are keyed by field name.</summary>
public class UnprocessableEntityResponseModel : ErrorMessageResponseModel
{
    [Required]
    public Dictionary<string, List<string>> Errors { get; set; } = [];
}
