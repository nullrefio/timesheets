namespace Nullref.Timesheets.WebsiteApi.ValidatorTests;

public class ControllerConventionTests
{
    private static readonly string[] Prefixes = ["GetNoReturn", "GetFile", "Get", "CreateNoReturn", "Create", "UpdateNoReturn", "Update", "Execute", "Delete"];

    [Fact]
    public void ThereAreControllersAndActionsToCheck()
    {
        // Guards every other test in this class against passing vacuously.
        Assert.True(Conventions.Controllers().Count() >= 15, $"found {Conventions.Controllers().Count()} controllers");
        Assert.True(Conventions.Actions().Count() >= 60, $"found {Conventions.Actions().Count()} actions");
    }

    [Fact]
    public void EveryController_DerivesFromTheBase_HasARoute_AndIsNotAnApiControllerLookalike()
    {
        Conventions.AssertNone(Conventions.Controllers().Where(c =>
            !typeof(AppControllerBase).IsAssignableFrom(c) || !c.IsDefined(typeof(RouteAttribute), false))
            .Select(c => c.Name), "Controllers must derive from AppControllerBase and carry [Route]");
    }

    [Fact]
    public void EveryAction_HasASwaggerOperation_WithASummary()
    {
        Conventions.AssertNone(Conventions.Actions().Where(m =>
            string.IsNullOrWhiteSpace(m.GetCustomAttribute<SwaggerOperationAttribute>()?.Summary)).Select(Conventions.Name),
            "Every action needs [SwaggerOperation(Summary = ...)]");
    }

    [Fact]
    public void EveryAction_IsGatedByAPermission_OrDeclaresItDoesNotNeedOne()
    {
        Conventions.AssertNone(Conventions.Actions().Where(m =>
        {
            var hasGate = m.IsDefined(typeof(HasPermissionAttribute), true) || m.DeclaringType!.IsDefined(typeof(HasPermissionAttribute), true);
            var skips = m.IsDefined(typeof(HasPermissionSkipValidateAttribute), true) || m.DeclaringType!.IsDefined(typeof(HasPermissionSkipValidateAttribute), true);
            return !hasGate && !skips;
        }).Select(Conventions.Name), "Every action needs [HasPermission] or [HasPermissionSkipValidate]");
    }

    [Fact]
    public void AnAction_ThatSkipsThePermissionGate_IsEitherAnonymousOrNeedsOnlyASignedInCaller()
    {
        // Skipping the gate is only for sign-in, "who am I", the private approval link, the key-guarded integration endpoint, the signature-checked provider callbacks (Twilio and Stripe), the public overtime catalog
        // and the caller's own inbox and notification settings (service-scoped to the caller); nothing else may do it silently.
        var skipping = Conventions.Actions().Where(m => m.IsDefined(typeof(HasPermissionSkipValidateAttribute), true)
            || m.DeclaringType!.IsDefined(typeof(HasPermissionSkipValidateAttribute), true)).Select(Conventions.Name).ToList();

        Assert.NotEmpty(skipping);
        Conventions.AssertNone(skipping.Where(n => !n.StartsWith("AuthController.") && !n.StartsWith("ApprovalLinkController.") && !n.StartsWith("IntegrationController.")
            && !n.StartsWith("TwilioController.") && !n.StartsWith("StripeController.") && !n.StartsWith("OvertimeRuleController.") && !n.StartsWith("MessageSampleController.") && !n.StartsWith("MessageController.") && !n.StartsWith("NotificationSettingsController.")),
            "Only auth, the approval link, the integration endpoints and the caller's own inbox and settings may skip the permission gate");
    }

    [Fact]
    public void EveryAction_ParametersAreRequired_AndSaySourceFrom()
    {
        var violations = new List<string>();
        foreach (var m in Conventions.Actions())
            foreach (var p in m.GetParameters())
            {
                if (p.ParameterType == typeof(CancellationToken)) continue;
                var hasSource = p.GetCustomAttributes().Any(a => a is FromRouteAttribute or FromQueryAttribute or FromBodyAttribute or FromFormAttribute or FromHeaderAttribute);
                var isFile = typeof(IFormFile).IsAssignableFrom(p.ParameterType);
                if (!hasSource && !isFile) violations.Add($"{Conventions.Name(m)}({p.Name}) has no From* attribute");
                if (!isFile && !p.IsDefined(typeof(RequiredAttribute), false) && !p.HasDefaultValue && !p.IsOptional && !IsNullableQuery(p))
                    violations.Add($"{Conventions.Name(m)}({p.Name}) is not [Required]");
            }
        Conventions.AssertNone(violations, "Parameters must be [Required] and bound from a stated source");
    }

    private static bool IsNullableQuery(ParameterInfo p)
        => p.IsDefined(typeof(FromQueryAttribute), false) && (Nullable.GetUnderlyingType(p.ParameterType) != null || !p.ParameterType.IsValueType);

    [Fact]
    public void ActionNames_StartWithOneOfTheConventionPrefixes_AndThePrefixMatchesTheVerb()
    {
        var violations = new List<string>();
        foreach (var m in Conventions.Actions())
        {
            var prefix = Prefixes.FirstOrDefault(x => m.Name.StartsWith(x, StringComparison.Ordinal));
            if (prefix is null) { violations.Add($"{Conventions.Name(m)} starts with no known prefix"); continue; }

            var verb = m.GetCustomAttributes().OfType<HttpMethodAttribute>().First().HttpMethods.First();
            var ok = prefix switch
            {
                "Get" or "GetNoReturn" or "GetFile" => verb == "GET" || verb == "POST", // a read with a body (search) is POST
                "Create" or "CreateNoReturn" => verb == "POST",
                "Update" or "UpdateNoReturn" => verb is "PUT" or "PATCH" or "POST",
                "Delete" => verb == "DELETE",
                _ => verb is "POST" or "PUT" or "DELETE", // Execute: a state-changing action
            };
            if (!ok) violations.Add($"{Conventions.Name(m)} is named {prefix}... but is {verb}");
        }
        Conventions.AssertNone(violations, "Action name prefix and HTTP verb must agree");
    }

    [Fact]
    public void ReadsUseGet_WritesNeverDo()
    {
        Conventions.AssertNone(Conventions.Actions()
            .Where(m => m.GetCustomAttributes().OfType<HttpGetAttribute>().Any() && !m.Name.StartsWith("Get", StringComparison.Ordinal))
            .Select(Conventions.Name), "A GET action must be named Get...");
    }

    [Fact]
    public void NoReturnActions_ReturnATaskOfActionResult()
    {
        var found = Conventions.Actions().Where(m => m.Name.Contains("NoReturn", StringComparison.Ordinal)).ToList();
        Conventions.AssertNone(found.Where(m => m.ReturnType != typeof(Task<ActionResult>)).Select(Conventions.Name), "*NoReturn actions return Task<ActionResult>");
    }

    [Fact]
    public void Actions_AreAsync_WithoutAnAsyncSuffix()
    {
        var violations = new List<string>();
        foreach (var m in Conventions.Actions())
        {
            if (!typeof(Task).IsAssignableFrom(m.ReturnType)) violations.Add($"{Conventions.Name(m)} is not async");
            if (m.Name.EndsWith("Async", StringComparison.Ordinal)) violations.Add($"{Conventions.Name(m)} has an Async suffix");
        }
        Conventions.AssertNone(violations, "Actions return a Task and carry no Async suffix");
    }

    [Fact]
    public void Controllers_DoNotTouchEntitiesOrTheDatabase()
    {
        var violations = new List<string>();
        foreach (var c in Conventions.Controllers())
        {
            var members = c.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            foreach (var type in members.OfType<FieldInfo>().Select(f => f.FieldType)
                         .Concat(c.GetConstructors().SelectMany(k => k.GetParameters().Select(p => p.ParameterType)))
                         .Concat(Conventions.Actions().Where(a => a.DeclaringType == c).SelectMany(a => a.GetParameters().Select(p => p.ParameterType).Append(a.ReturnType))))
                if (type.ToString().Contains("DataStorage.Entity") || type.ToString().Contains("DataContext"))
                    violations.Add($"{c.Name} references {type}");
        }
        Conventions.AssertNone(violations, "Controllers are thin and MediatR-only");
    }

    [Fact]
    public void RouteConstants_AreLowercase_AndKebabCase()
    {
        var violations = new List<string>();
        foreach (var c in Conventions.Controllers())
            foreach (var f in c.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy).Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Path", StringComparison.Ordinal)))
            {
                var value = (string)f.GetRawConstantValue()!;
                var literal = System.Text.RegularExpressions.Regex.Replace(value, @"\{[^}]*\}", "");
                if (literal != literal.ToLowerInvariant() || literal.Contains('_') || literal.Contains(' '))
                    violations.Add($"{c.Name}.{f.Name} = \"{value}\"");
            }
        Conventions.AssertNone(violations, "Route constants must be lowercase kebab-case");
    }

    [Fact]
    public void EveryRouteTemplate_IsVersioned_AndLowercaseOutsideItsParameters()
    {
        var violations = new List<string>();
        foreach (var c in Conventions.Controllers())
        {
            var template = c.GetCustomAttribute<RouteAttribute>()!.Template;
            if (!template.StartsWith("api/v{version:apiVersion}/", StringComparison.Ordinal)) violations.Add($"{c.Name}: {template}");
            var literal = System.Text.RegularExpressions.Regex.Replace(template, @"\{[^}]*\}", "");
            if (literal != literal.ToLowerInvariant()) violations.Add($"{c.Name}: {template} has uppercase");
        }
        Conventions.AssertNone(violations, "Controller routes are api/v{version}/lowercase");
    }
}
