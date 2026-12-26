using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.WebsiteApi.ValidatorTests;

public class ModelConventionTests
{
    [Fact]
    public void ThereAreModelsToCheck() => Assert.True(Conventions.Models().Count() >= 45, $"found {Conventions.Models().Count()} models");

    [Fact]
    public void Models_NeverExposeEntities()
    {
        var violations = new List<string>();
        foreach (var t in Conventions.Models())
            foreach (var p in Conventions.Properties(t))
                if (Mentions(p.PropertyType, "DataStorage.Entity")) violations.Add($"{t.Name}.{p.Name}");
        Conventions.AssertNone(violations, "Models must not reference entity types");
    }

    private static bool Mentions(Type t, string fragment)
        => t.ToString().Contains(fragment, StringComparison.Ordinal);

    [Fact]
    public void SaveModels_BoundTheirStrings()
    {
        // Input models only: a string with no MaxLength is an unbounded write.
        var violations = new List<string>();
        foreach (var t in Conventions.Models().Where(IsInput))
            foreach (var p in Conventions.Properties(t).Where(p => p.PropertyType == typeof(string) && p.SetMethod is { IsPublic: true }))
                if (!p.IsDefined(typeof(MaxLengthAttribute), true) && !p.IsDefined(typeof(StringLengthAttribute), true))
                    violations.Add($"{t.Name}.{p.Name}");
        Conventions.AssertNone(violations, "Input string properties need [MaxLength] or [StringLength]");
    }

    [Fact]
    public void InputEnums_AreMarkedEnumDataType()
    {
        var violations = new List<string>();
        foreach (var t in Conventions.Models().Where(IsInput))
            foreach (var p in Conventions.Properties(t).Where(p => p.SetMethod is { IsPublic: true } && Conventions.Unwrap(p.PropertyType).IsEnum))
                if (!p.IsDefined(typeof(EnumDataTypeAttribute), true)) violations.Add($"{t.Name}.{p.Name}");
        Conventions.AssertNone(violations, "Input enum properties need [EnumDataType]");
    }

    [Fact]
    public void AutoTrim_IsOnlyUsedOnTypesThatValidate()
    {
        // [AutoTrim] is applied by Validate(); a type without IValidatableObject would never be trimmed.
        var violations = Conventions.Models()
            .Where(t => Conventions.Properties(t).Any(p => p.IsDefined(typeof(AutoTrimAttribute), true)))
            .Where(t => !typeof(IValidatableObject).IsAssignableFrom(t))
            .Select(t => t.Name);
        Conventions.AssertNone(violations, "[AutoTrim] needs IValidatableObject");
    }

    [Fact]
    public void AutoTrim_IsUsedSomewhere()
        => Assert.Contains(Conventions.Models(), t => Conventions.Properties(t).Any(p => p.IsDefined(typeof(AutoTrimAttribute), true)));

    [Fact]
    public void InputModels_ImplementIValidatableObject()
    {
        Conventions.AssertNone(Conventions.Models().Where(IsInput).Where(t => !typeof(IValidatableObject).IsAssignableFrom(t)).Select(t => t.Name),
            "Save*/Create*/Request*/Open*/Add*/Reset*/Accept*/*QueryModel models must validate themselves");
    }

    [Fact]
    public void ServerOnlyFields_OfResponseModels_HaveNoPublicSetters()
    {
        // Response models are filled by the service: setters are internal so a controller cannot forge them.
        var violations = new List<string>();
        foreach (var t in Conventions.Models().Where(t => !IsInput(t) && (t.Name.EndsWith("Model") && !t.Name.EndsWith("FilterModel") && !t.Name.EndsWith("QueryModel"))))
            foreach (var p in Conventions.Properties(t).Where(p => p.SetMethod is { IsPublic: true }))
                violations.Add($"{t.Name}.{p.Name}");
        Conventions.AssertNone(violations, "Response model setters must be internal");
    }

    private static bool IsInput(Type t)
        => t.Name.StartsWith("Save", StringComparison.Ordinal) || t.Name.StartsWith("Create", StringComparison.Ordinal)
        || t.Name.StartsWith("Request", StringComparison.Ordinal) || t.Name.StartsWith("Open", StringComparison.Ordinal)
        || t.Name.StartsWith("Add", StringComparison.Ordinal) || t.Name.StartsWith("Update", StringComparison.Ordinal) || t.Name.StartsWith("Change", StringComparison.Ordinal) || t.Name.StartsWith("Login", StringComparison.Ordinal)
        || t.Name.StartsWith("Reset", StringComparison.Ordinal) || t.Name.StartsWith("Accept", StringComparison.Ordinal)
        || t.Name.EndsWith("FilterModel", StringComparison.Ordinal) || t.Name.EndsWith("QueryModel", StringComparison.Ordinal) || t.Name is "RejectModel" or "VoidInvoiceModel" or "SubmitTimesheetModel" or "ApproveTimesheetModel" or "ApproveManyModel" or "ReceiveTwilioReplyModel" or "IssueInvoiceModel" or "ReceiveStripeEventModel";
}

public class ServiceConventionTests
{
    [Fact]
    public void EveryService_IsScopedLifetime_AndDerivesFromServiceBase()
    {
        var services = Conventions.Services.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true } && t.Name.EndsWith("Service", StringComparison.Ordinal) && t.Namespace!.Contains(".Features."))
            .ToList();

        Assert.True(services.Count >= 15);
        Conventions.AssertNone(services.Where(t => !t.IsDefined(typeof(Nullref.Common.DependencyInjection.ScopedLifetimeAttribute), false)).Select(t => t.Name), "Services need [ScopedLifetime]");
        Conventions.AssertNone(services.Where(t => t.Name != "TokenService" && !typeof(ServiceBase).IsAssignableFrom(t)).Select(t => t.Name), "Services derive from ServiceBase (TokenService is a pure signer with no database)");
    }

    /// <summary>Internal helpers the other services call; no controller reaches them, so they have no generated request.</summary>
    private static readonly string[] NotCqrs = ["IPayCalculationService", "INotificationService", "ITokenService"];

    [Fact]
    public void ServiceInterfaces_HaveNoAsyncSuffix_AndOnlyCqrsMethods()
    {
        var violations = new List<string>();
        foreach (var i in Conventions.Services.GetTypes().Where(t => t.IsInterface && t.Name.StartsWith("I") && t.Name.EndsWith("Service") && t.Namespace!.Contains(".Features.") && !NotCqrs.Contains(t.Name)))
            foreach (var m in i.GetMethods())
            {
                if (m.Name.EndsWith("Async", StringComparison.Ordinal)) violations.Add($"{i.Name}.{m.Name} has an Async suffix");
                var tagged = m.GetCustomAttributes().Any(a => a.GetType().Name is "QueryMethodAttribute" or "CommandMethodAttribute");
                if (!tagged) violations.Add($"{i.Name}.{m.Name} is neither [QueryMethod] nor [CommandMethod]");
            }
        Conventions.AssertNone(violations, "Service interface methods");
    }

    [Fact]
    public void EveryController_UsesOnlyGeneratedRequests_NotServices()
    {
        var violations = new List<string>();
        foreach (var c in Conventions.Controllers())
            foreach (var p in c.GetConstructors().SelectMany(k => k.GetParameters()))
                if (p.ParameterType.Name.EndsWith("Service", StringComparison.Ordinal)) violations.Add($"{c.Name} injects {p.ParameterType.Name}");
        Conventions.AssertNone(violations, "Controllers talk to MediatR, never a service directly");
    }
}

public class DefaultApiResponsesTests
{
    [Fact]
    public void EveryPrefix_Documents401_403_404_422_And429()
    {
        var methods = typeof(DefaultApiResponses).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        Assert.Equal(9, methods.Length);
        var violations = new List<string>();
        foreach (var m in methods)
        {
            var codes = m.GetCustomAttributes<ProducesResponseTypeAttribute>().Select(a => a.StatusCode).ToHashSet();
            foreach (var code in new[] { 401, 403, 404, 422, 429 })
                if (!codes.Contains(code)) violations.Add($"{m.Name} lacks {code}");
        }
        Conventions.AssertNone(violations, "Documented responses");
    }
}
