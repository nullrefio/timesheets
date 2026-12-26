
namespace Nullref.Timesheets.WebsiteApi.ValidatorTests;

/// <summary>Reflection helpers shared by the convention tests. (FluentReflection is not in the local feed.)</summary>
internal static class Conventions
{
    public static readonly Assembly Api = typeof(AppControllerBase).Assembly;
    public static readonly Assembly Services = typeof(ServiceBase).Assembly;

    public static IEnumerable<Type> Controllers()
        => Api.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t));

    public static IEnumerable<MethodInfo> Actions()
        => Controllers().SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes().OfType<HttpMethodAttribute>().Any()));

    public static string Name(MethodInfo m) => $"{m.DeclaringType!.Name}.{m.Name}";

    /// <summary>The request and response models: public non-abstract classes in a Models namespace of the Services.Core assembly.</summary>
    public static IEnumerable<Type> Models()
        => Services.GetTypes().Where(t => t is { IsClass: true, IsPublic: true, IsAbstract: false }
            && t.Namespace is { } ns && ns.Contains(".Models") && !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false));

    public static IEnumerable<PropertyInfo> Properties(Type t) => t.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    public static Type Unwrap(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t;
    }

    /// <summary>Reports every violation at once rather than the first one.</summary>
    public static void AssertNone(IEnumerable<string> violations, string rule)
    {
        var list = violations.ToList();
        Assert.True(list.Count == 0, $"{rule}:{Environment.NewLine}  " + string.Join(Environment.NewLine + "  ", list));
    }
}
