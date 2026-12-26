using System.Net;
using System.Net.Http.Json;
using Nullref.Common.Testing;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.WebsiteApi.Controllers;
using Nullref.Timesheets.WebsiteApi.Models;

namespace Nullref.Timesheets.WebsiteApi.Tests;

public class AuthControllerIT : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthControllerIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string Url(string path) => $"/api/v1/{AuthController.ControllerMainPath}/{path}";

    [Fact]
    public async Task Me_WithoutToken_Is401()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(Url(AuthController.MePath));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithGarbageToken_Is401()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "not-a-token");

        var response = await client.GetAsync(Url(AuthController.MePath));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ThenMe_ReturnsTheAccountAndItsPermissions()
    {
        var (_, user) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        using var anonymous = _factory.CreateClient();

        var login = await anonymous.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = user.Email, Password = CustomWebApplicationFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResultModelDto>();
        Assert.False(string.IsNullOrEmpty(token?.AccessToken));

        anonymous.DefaultRequestHeaders.Authorization = new("Bearer", token!.AccessToken);
        var me = await anonymous.GetAsync(Url(AuthController.MePath));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var body = await me.Content.ReadAsStringAsync();
        Assert.Contains("\"InvoiceManage\"", body);       // enums travel as names
        Assert.DoesNotContain("\"PayrollManage\"", body);  // Billing cannot export payroll
    }

    [Fact]
    public async Task Login_WithWrongPassword_Is401_AndUnknownEmailLooksTheSame()
    {
        var (_, user) = await _factory.CreateClientFor(UserRoleConstants.Viewer);
        using var client = _factory.CreateClient();

        var wrong = await client.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = user.Email, Password = "Wrong-password-9" });
        var unknown = await client.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = "nobody@example.com", Password = "Wrong-password-9" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var a = await wrong.Content.ReadFromJsonAsync<ErrorMessageResponseModel>();
        var b = await unknown.Content.ReadFromJsonAsync<ErrorMessageResponseModel>();
        Assert.Equal(a!.Title, b!.Title);
        Assert.Equal(a.Detail, b.Detail);
    }

    [Fact]
    public async Task Login_IsRateLimited()
    {
        using var factory = new CustomWebApplicationFactory(new() { ["RateLimit:LoginPerMinute"] = "3" });
        using var client = factory.CreateClient();
        var body = new LoginModel { Email = "nobody@example.com", Password = "Wrong-password-9" };

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await client.PostAsJsonAsync(Url(AuthController.LoginPath), body)).StatusCode);

        Assert.Equal(3, statuses.Count(x => x == HttpStatusCode.Unauthorized));
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Clinician_CannotListInvoices_Is403()
    {
        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Clinician);

        var response = await client.GetAsync($"/api/v1/{InvoiceController.ControllerMainPath}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ApprovalLink_UnknownToken_Is404_WithoutSignIn()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync($"/api/v1/{ApprovalLinkController.ControllerMainPath}/{new string('a', 43)}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ApprovalLink_IsRateLimited()
    {
        using var factory = new CustomWebApplicationFactory(new() { ["RateLimit:ApprovalLinkPerMinute"] = "2" });
        using var client = factory.CreateClient();
        var url = $"/api/v1/{ApprovalLinkController.ControllerMainPath}/{new string('b', 43)}";

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.GetAsync(url)).StatusCode);

        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.NotFound));
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Responses_CarrySecurityHeaders_AndAreNotCached()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(Url(AuthController.MePath));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-store", response.Headers.GetValues("Cache-Control").Single());
    }

    [Fact]
    public async Task ATokenIssuedBeforeAPasswordChange_Is401_AndTheNewOneWorks()
    {
        var (client, user) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Url(AuthController.MePath))).StatusCode);

        using var other = _factory.CreateClient();
        var login = await other.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = user.Email, Password = CustomWebApplicationFactory.Password });
        var otherToken = (await login.Content.ReadFromJsonAsync<TokenResultModelDto>())!.AccessToken;
        other.DefaultRequestHeaders.Authorization = new("Bearer", otherToken);

        var change = await client.PutAsJsonAsync(Url(AuthController.PasswordPath), new ChangePasswordModel { CurrentPassword = CustomWebApplicationFactory.Password, NewPassword = "changed-password-8" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        var fresh = (await change.Content.ReadFromJsonAsync<TokenResultModelDto>())!.AccessToken;

        // The session that changed it was signed out by the change, and so was every other one.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Url(AuthController.MePath))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(Url(AuthController.MePath))).StatusCode);

        other.DefaultRequestHeaders.Authorization = new("Bearer", fresh);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync(Url(AuthController.MePath))).StatusCode);
    }

    [Fact]
    public async Task ATokenIssuedBeforeADeactivationOrARoleChange_Is401()
    {
        var (admin, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);
        var (victim, user) = await _factory.CreateClientFor(UserRoleConstants.Billing);

        var promote = await admin.PutAsJsonAsync($"/api/v1/{UserController.ControllerMainPath}/{user.Id}",
            new UpdateUserModel { DisplayName = "Billing", Role = UserRoleConstants.Payroll, IsActive = true });
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await victim.GetAsync(Url(AuthController.MePath))).StatusCode);

        using var again = _factory.CreateClient();
        var login = await again.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = user.Email, Password = CustomWebApplicationFactory.Password });
        again.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<TokenResultModelDto>())!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await again.GetAsync(Url(AuthController.MePath))).StatusCode);

        await admin.PutAsJsonAsync($"/api/v1/{UserController.ControllerMainPath}/{user.Id}",
            new UpdateUserModel { DisplayName = "Billing", Role = UserRoleConstants.Payroll, IsActive = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await again.GetAsync(Url(AuthController.MePath))).StatusCode);
    }

    [Fact]
    public async Task APasswordResetRequest_Is202_ForAKnownAndAnUnknownAddress_Alike()
    {
        var (_, user) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        using var client = _factory.CreateClient();

        var known = await client.PostAsJsonAsync(Url(AuthController.PasswordResetPath), new RequestPasswordResetModel { Email = user.Email });
        var unknown = await client.PostAsJsonAsync(Url(AuthController.PasswordResetPath), new RequestPasswordResetModel { Email = "nobody@example.com" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnInvitedPerson_ChoosesAPasswordFromTheLink_AndSignsIn()
    {
        var (admin, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);
        var email = $"invitee-{Guid.NewGuid():N}@example.com";

        var created = await admin.PostAsJsonAsync($"/api/v1/{UserController.ControllerMainPath}", new CreateUserModel { Email = email, DisplayName = "Invitee", Role = UserRoleConstants.Billing });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Contains("\"Invited\"", await created.Content.ReadAsStringAsync());

        using var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = email, Password = "whatever-pass-1" })).StatusCode);

        string token;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();
            var body = context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.AccountInvited && x.RecipientAddress == email).Select(x => x.TextBody).First();
            token = Regex.Match(body, "/invite/(?<t>[A-Za-z0-9_-]+)").Groups["t"].Value;
        }

        var info = await client.GetAsync(Url($"{AuthController.InvitePath}/{token}"));
        Assert.Equal(HttpStatusCode.OK, info.StatusCode);
        Assert.Contains(email, await info.Content.ReadAsStringAsync());

        var accept = await client.PostAsJsonAsync(Url($"{AuthController.InvitePath}/{token}"), new AcceptInviteModel { Password = "my-first-password-1" });
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Url($"{AuthController.InvitePath}/{token}"), new AcceptInviteModel { Password = "my-first-password-1" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Url(AuthController.LoginPath), new LoginModel { Email = email, Password = "my-first-password-1" })).StatusCode);
    }

    [Fact]
    public async Task TheRecoveryEndpoints_AreUnknownTokensNotFound_AndRateLimited()
    {
        using var factory = new CustomWebApplicationFactory(new() { ["RateLimit:RecoveryPerMinute"] = "2" });
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.GetAsync(Url($"{AuthController.InvitePath}/{new string('c', 43)}"))).StatusCode);

        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.NotFound));
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task ProfileUpdate_NeedsASignedInCaller_AndChangesTheName()
    {
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(Url(AuthController.ProfilePath), new UpdateProfileModel { DisplayName = "x" })).StatusCode);

        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        var response = await client.PutAsJsonAsync(Url(AuthController.ProfilePath), new UpdateProfileModel { DisplayName = "Robin" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Robin", await response.Content.ReadAsStringAsync());
    }

    // The wire shape of TokenResultModel, whose properties have internal setters.
    private sealed record TokenResultModelDto(string AccessToken);
}
