using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Nullref.Timesheets.Infrastructure;
using Nullref.Timesheets.WebsiteApi.Controllers;
using Nullref.Timesheets.WebsiteApi.Controllers.Assignment;
using Nullref.Timesheets.WebsiteApi.Controllers.Facility;
using Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>
/// The 401 test every controller needs (standards.md §25): each action of <typeparamref name="TController"/>, called with no
/// token, answers 401 (never 200, 403 or 500), whatever the route parameters and body are. The action list comes from
/// reflection, so a new action is covered the day it is added.
/// </summary>
public abstract class ControllerITBase<TController> : IClassFixture<CustomWebApplicationFactory>
    where TController : ControllerBase
{
    private readonly CustomWebApplicationFactory _factory;

    protected ControllerITBase(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public static IEnumerable<object[]> SecuredActions()
        => ActionsOf(typeof(TController)).Where(m => !IsAnonymous(m)).Select(m => new object[] { m.Name });

    [Theory]
    [MemberData(nameof(SecuredActions))]
    public async Task Action_WithoutToken_Is401(string actionName)
    {
        // Arrange
        var action = ActionsOf(typeof(TController)).Single(m => m.Name == actionName);
        var (verb, url) = Route(action);
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(verb), url);
        if (action.GetParameters().Any(x => typeof(Microsoft.AspNetCore.Http.IFormFile).IsAssignableFrom(x.ParameterType)))
            request.Content = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "receipt.png" } };
        else if (verb is "POST" or "PUT" or "PATCH")
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void TheControllerHasSecuredActionsToTest() => Assert.NotEmpty(SecuredActions());

    internal static IEnumerable<MethodInfo> ActionsOf(Type controller)
        => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes().OfType<HttpMethodAttribute>().Any());

    internal static bool IsAnonymous(MethodInfo m) => m.IsDefined(typeof(AllowAnonymousAttribute), true);

    /// <summary>The verb and a concrete URL: version 1, GUID segments filled with a random GUID, other segments with "x".</summary>
    internal static (string Verb, string Url) Route(MethodInfo action)
    {
        var http = action.GetCustomAttributes().OfType<HttpMethodAttribute>().First();
        var controller = action.DeclaringType!.GetCustomAttribute<RouteAttribute>()!.Template;
        var template = string.IsNullOrEmpty(http.Template) ? controller : $"{controller}/{http.Template}";
        var url = Regex.Replace(template, @"\{(?<name>[^}:?]+)(?::(?<constraint>[^}]+))?\}", match =>
            match.Groups["name"].Value == "version" ? "1"
            : match.Groups["constraint"].Value == "guid" ? Guid.NewGuid().ToString()
            : "x");
        return (http.HttpMethods.First(), "/" + url);
    }
}

/// <summary>Every action here is anonymous by design (the private link is the credential), so the contract is "unknown token = uniform 404", never 401 or 500.</summary>
public class ApprovalLinkControllerIT(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public void EveryActionIsAnonymous()
        => Assert.All(ControllerITBase<ApprovalLinkController>.ActionsOf(typeof(ApprovalLinkController)), m => Assert.True(ControllerITBase<ApprovalLinkController>.IsAnonymous(m), m.Name));

    [Fact]
    public async Task Actions_WithAnUnknownToken_Are404_WithoutAnAccount()
    {
        using var client = factory.CreateClient();
        foreach (var action in ControllerITBase<ApprovalLinkController>.ActionsOf(typeof(ApprovalLinkController)))
        {
            var (verb, url) = ControllerITBase<ApprovalLinkController>.Route(action);
            using var request = new HttpRequestMessage(new HttpMethod(verb), url.Replace("/x", "/" + SecureToken.Generate()));
            if (verb == "POST") request.Content = new StringContent("{\"reason\":\"The hours are wrong\"}", System.Text.Encoding.UTF8, "application/json");

            var response = await client.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{action.Name}: {(int)response.StatusCode}");
        }
    }
}
/// <summary>The provider callback is anonymous by design (its signature is the credential): unsigned, it is a uniform 404, never 401, 200 or 500.</summary>
public class TwilioControllerIT(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task Status_WithoutAValidSignature_Is404()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/integration/twilio/status")
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("MessageSid", "SM1"), new KeyValuePair<string, string>("MessageStatus", "delivered")]),
        };
        request.Headers.Add("X-Twilio-Signature", "not-a-signature");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Inbound_WithoutAValidSignature_Is404()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/integration/twilio/inbound")
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("From", "+12025550143"), new KeyValuePair<string, string>("Body", "YES")]),
        };
        request.Headers.Add("X-Twilio-Signature", "not-a-signature");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
public class AuditControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<AuditController>(factory);
public class DigestControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<DigestController>(factory);
public class EarningsControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<EarningsController>(factory);
public class FacilityPortalControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityPortalController>(factory);
public class AssignmentControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<AssignmentController>(factory);
public class AssignmentRateCardControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<AssignmentRateCardController>(factory);
public class ClinicianControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<ClinicianController>(factory);
public class FacilityApproverControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityApproverController>(factory);
public class FacilityControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityController>(factory);
public class FacilityHolidayControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityHolidayController>(factory);
public class FacilityBillingControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityBillingController>(factory);
public class InvoiceControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<InvoiceController>(factory);
public class MessageControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<MessageController>(factory);
public class NotificationSettingsControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<NotificationSettingsController>(factory);
public class PayrollBatchControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<PayrollBatchController>(factory);
public class PayrollExportSettingControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<PayrollExportSettingController>(factory);
public class TimesheetFlagControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetFlagController>(factory);
public class TimesheetApprovalControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetApprovalController>(factory);
public class TimesheetControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetController>(factory);
public class TimesheetCorrectionControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetCorrectionController>(factory);
public class TimesheetEntryControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetEntryController>(factory);
public class TimesheetBulkControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetBulkController>(factory);
public class AssignmentShiftTemplateControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<AssignmentShiftTemplateController>(factory);
public class TimesheetAttestationControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetAttestationController>(factory);
public class TimesheetExpenseCorrectionControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetExpenseCorrectionController>(factory);
public class GsaPerDiemControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<GsaPerDiemController>(factory);
public class CredentialControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<CredentialController>(factory);
public class DelegationControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<DelegationController>(factory);
public class ApprovalBulkControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<ApprovalBulkController>(factory);
public class OvertimeRuleControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<OvertimeRuleController>(factory);
/// <summary>The message samples are public (the home page shows them): no token needed, and nothing in them is a customer's.</summary>
public class MessageSampleControllerIT(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public void EveryActionIsAnonymous()
        => Assert.All(ControllerITBase<MessageSampleController>.ActionsOf(typeof(MessageSampleController)), m => Assert.True(ControllerITBase<MessageSampleController>.IsAnonymous(m), m.Name));

    [Fact]
    public async Task Get_WithoutAToken_ReturnsTheStory()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/message-sample");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Timesheet ready: Jordan Lee", body);
        Assert.Contains("InvoiceIssued", body);
    }
}
public class MileageRateControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<MileageRateController>(factory);
public class FacilityExpenseRuleControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<FacilityExpenseRuleController>(factory);
public class TimesheetMessageControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetMessageController>(factory);
public class TimesheetExpenseControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetExpenseController>(factory);
public class ClockControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<ClockController>(factory);
public class TimesheetDocumentControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<TimesheetDocumentController>(factory);
public class UserControllerIT(CustomWebApplicationFactory factory) : ControllerITBase<UserController>(factory);

/// <summary>Stripe's callback is anonymous by design (its signature is the credential): unsigned, it is a uniform 404, never 401, 200 or 500.</summary>
public class StripeControllerIT(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task Event_WithoutAValidSignature_Is404()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/integration/stripe/event")
        {
            Content = new StringContent("""{"type":"checkout.session.completed"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Stripe-Signature", "t=1,v1=not-a-signature");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

public class AnonymousEndpointsTests
{
    [Fact]
    public void OnlyLoginTheApprovalLinkTheKeyGuardedIntegrationAndThePublicCatalogAreAnonymous()
    {
        var anonymous = typeof(AppControllerBase).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => ControllerITBase<AuthController>.ActionsOf(t))
            .Where(ControllerITBase<AuthController>.IsAnonymous)
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}")
            .OrderBy(x => x)
            .ToList();

        Assert.Equal(17, anonymous.Count); // The public message samples (the home page), the public overtime catalog (the Pay rules page), Auth.Login, the seven recovery actions (reset request, reset page and set, invite page and accept, sign-in-link request and redeem), the three approval-link actions, the integration placement, the two signature-checked Twilio callbacks (delivery status and received text) and the signature-checked Stripe event
        Assert.All(anonymous, n => Assert.True(
            n.StartsWith("AuthController.") || n.StartsWith("ApprovalLinkController.") || n.StartsWith("IntegrationController.") || n.StartsWith("OvertimeRuleController.") || n.StartsWith("MessageSampleController.") || n.StartsWith("TwilioController.") || n.StartsWith("StripeController."), n));
    }

    [Fact]
    public void EveryIntegrationActionDemandsTheIntegrationKey()
    {
        var actions = ControllerITBase<AuthController>.ActionsOf(typeof(IntegrationController)).ToList();

        Assert.NotEmpty(actions);
        Assert.All(actions, a => Assert.NotNull(a.GetCustomAttribute<Startup.RequireIntegrationKeyAttribute>()));
    }
}
