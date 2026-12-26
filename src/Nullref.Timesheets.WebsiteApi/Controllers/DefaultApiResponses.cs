using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Nullref.Timesheets.WebsiteApi.Models;

[assembly: ApiConventionType(typeof(Nullref.Timesheets.WebsiteApi.Controllers.DefaultApiResponses))]

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// The documented responses of an action, chosen by the prefix of its name (standards.md §16). The first matching prefix
/// in declaration order wins, so the longer names are declared before the names they start with. Every action also
/// documents 401, 403, 404, 422 and 429. An explicit <c>[ProducesResponseType]</c> on an action replaces the convention.
/// </summary>
public static class DefaultApiResponses
{
    private const string Prefix = nameof(ApiConventionNameMatchBehavior.Prefix);

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void GetNoReturn([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(FileResult))]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void GetFile([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Get([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void CreateNoReturn([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Create([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void UpdateNoReturn([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Update([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Execute([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Delete([ApiConventionTypeMatch(ApiConventionTypeMatchBehavior.Any)] params object[] parameters) { }
}
