using System.Reflection;
using Innovayse.Hostpanel.Plugins.Paystack.Application;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Architecture;

/// <summary>
/// Pins the layer rules of the plugin: Domain depends on nothing of ours, Application depends on Domain and its own
/// ports, and only Infrastructure knows the outside world. The one exception is the entry point, which composes the
/// layers. The check reads the signatures and local variables of every member through reflection, private ones
/// included.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>
    /// The root namespace of the plugin.
    /// </summary>
    private const string Root = "Innovayse.Hostpanel.Plugins.Paystack";

    /// <summary>
    /// The members the reflection walk looks at: everything declared on the type itself.
    /// </summary>
    private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The plugin assembly.
    /// </summary>
    private static readonly Assembly PluginAssembly = typeof(PaystackPaymentGateway).Assembly;

    /// <summary>
    /// Domain rules and value types never reach the other layers.
    /// </summary>
    [Fact]
    public void Domain_Types_DoNotReferenceApplicationOrInfrastructure()
    {
        var offences = Offences(TypesIn("Domain"), Root + ".Application", Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Domain stays free of HTTP, configuration and logging.
    /// </summary>
    [Fact]
    public void Domain_Types_DoNotReferenceHttpConfigurationOrLogging()
    {
        var offences = Offences(
            TypesIn("Domain"),
            "System.Net.Http",
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.Logging");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Application talks to the outside only through its ports; the entry point alone composes Infrastructure.
    /// </summary>
    [Fact]
    public void Application_Types_DoNotReferenceInfrastructureExceptTheEntryPoint()
    {
        var types = TypesIn("Application").Where(t => Outermost(t) != typeof(PaystackPaymentGateway));

        var offences = Offences(types, Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Infrastructure implements the ports of Application and never reaches back to the entry point.
    /// </summary>
    [Fact]
    public void Infrastructure_Types_DoNotReferenceTheEntryPoint()
    {
        var offences = Offences(TypesIn("Infrastructure"), typeof(PaystackPaymentGateway).FullName!);

        Assert.Empty(offences);
    }

    /// <summary>
    /// Every layer holds types, so the checks above cannot pass by looking at nothing.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void Layer_Folder_HoldsTypes(string layer)
    {
        Assert.NotEmpty(TypesIn(layer));
    }

    /// <summary>
    /// No type of the plugin sits outside the three layer folders (types the compiler embeds are not the plugin's).
    /// </summary>
    [Fact]
    public void Plugin_Types_LiveInALayer()
    {
        Assert.Empty(StrayTypes(PluginAssembly.GetTypes()));
    }

    /// <summary>
    /// The walk really finds a reference: types planted to reference a forbidden namespace in a property, a method
    /// parameter and a return type are each reported, so the rules above cannot pass by missing something.
    /// </summary>
    [Fact]
    public void Offences_PlantedReferences_AreReported()
    {
        var planted = new[] { typeof(PlantedByProperty), typeof(PlantedByParameter), typeof(PlantedByReturnType) };

        var offences = Offences(planted, "System.Net.Http");

        Assert.Equal(planted.Length, offences.Count);
        foreach (var type in planted)
        {
            Assert.Contains(offences, line => line.StartsWith(type.FullName!, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// A type that references nothing forbidden is not reported, so the walk does not report everything.
    /// </summary>
    [Fact]
    public void Offences_TypeWithoutForbiddenReferences_IsNotReported()
    {
        Assert.Empty(Offences([typeof(PlantedClean)], "System.Net.Http"));
    }

    /// <summary>
    /// A type under the plugin namespace but outside the three layers is reported as stray, so the layer check is not
    /// vacuous.
    /// </summary>
    [Fact]
    public void StrayTypes_TypeOutsideEveryLayer_IsReported()
    {
        var stray = StrayTypes([typeof(LayerDependencyTests)]);

        Assert.Equal(typeof(LayerDependencyTests).FullName, Assert.Single(stray));
    }

    /// <summary>
    /// Lists the types under the plugin namespace that sit in none of the three layers.
    /// </summary>
    /// <param name="types">The types to check.</param>
    /// <returns>The full names of the stray types.</returns>
    private static List<string?> StrayTypes(IEnumerable<Type> types)
    {
        return types
            .Where(t => IsUnder(t.Namespace, Root))
            .Where(t => !IsInLayer(t, "Domain") && !IsInLayer(t, "Application") && !IsInLayer(t, "Infrastructure"))
            .Select(t => t.FullName)
            .ToList();
    }

    /// <summary>
    /// Lists the types of one layer, nested and compiler generated ones included.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    /// <returns>The types.</returns>
    private static List<Type> TypesIn(string layer)
    {
        return PluginAssembly.GetTypes().Where(t => IsInLayer(t, layer)).ToList();
    }

    /// <summary>
    /// Tells whether a type belongs to a layer by its namespace.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="layer">The layer folder.</param>
    /// <returns><see langword="true"/> when the namespace is the layer's or below it.</returns>
    private static bool IsInLayer(Type type, string layer)
    {
        return IsUnder(type.Namespace, Root + "." + layer);
    }

    /// <summary>
    /// Tells whether a namespace is the prefix itself or lies below it.
    /// </summary>
    /// <param name="ns">The namespace, possibly <see langword="null"/>.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns><see langword="true"/> for the prefix itself or anything below it.</returns>
    private static bool IsUnder(string? ns, string prefix)
    {
        return ns is not null && (ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds the type a nested type was declared in, however deep.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The outermost declaring type, or the type itself.</returns>
    private static Type Outermost(Type type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>
    /// Finds every reference from the given types to a forbidden namespace or type.
    /// </summary>
    /// <param name="types">The types to inspect.</param>
    /// <param name="forbidden">The forbidden namespace or full type name prefixes.</param>
    /// <returns>One line per offence, naming the type and what it references.</returns>
    private static List<string> Offences(IEnumerable<Type> types, params string[] forbidden)
    {
        var offences = new List<string>();
        foreach (var type in types)
        {
            foreach (var referenced in ReferencedTypes(type))
            {
                var name = referenced.FullName ?? referenced.Namespace;
                if (name is not null && forbidden.Any(f => IsUnder(name, f)))
                {
                    offences.Add($"{type.FullName} references {name}");
                }
            }
        }

        return offences.Distinct().ToList();
    }

    /// <summary>
    /// Collects the types a type mentions: base type, interfaces, fields, properties, method and constructor signatures
    /// and locals.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The mentioned types, generic arguments and element types unwrapped.</returns>
    private static IEnumerable<Type> ReferencedTypes(Type type)
    {
        var found = new List<Type>();
        if (type.BaseType is not null)
        {
            found.Add(type.BaseType);
        }

        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(AllMembers).Select(f => f.FieldType));
        found.AddRange(type.GetProperties(AllMembers).Select(p => p.PropertyType));
        foreach (var method in type.GetMethods(AllMembers))
        {
            found.Add(method.ReturnType);
            found.AddRange(method.GetParameters().Select(p => p.ParameterType));
            found.AddRange(LocalsOf(method));
        }

        foreach (var constructor in type.GetConstructors(AllMembers))
        {
            found.AddRange(constructor.GetParameters().Select(p => p.ParameterType));
            found.AddRange(LocalsOf(constructor));
        }

        return found.SelectMany(Unwrap);
    }

    /// <summary>
    /// Reads the types of a member's local variables.
    /// </summary>
    /// <param name="member">The method or constructor.</param>
    /// <returns>The local variable types; empty for a member without a body.</returns>
    private static IEnumerable<Type> LocalsOf(MethodBase member)
    {
        return member.GetMethodBody()?.LocalVariables.Select(l => l.LocalType) ?? [];
    }

    /// <summary>
    /// Unwraps arrays, references and generic arguments down to the types they mention.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The type and everything it is built from.</returns>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;
        if (type.HasElementType && type.GetElementType() is { } element)
        {
            foreach (var inner in Unwrap(element))
            {
                yield return inner;
            }
        }

        if (type.IsConstructedGenericType)
        {
            foreach (var argument in type.GetGenericArguments().SelectMany(Unwrap))
            {
                yield return argument;
            }
        }
    }

    /// <summary>
    /// A planted type that references the HTTP namespace through a property.
    /// </summary>
    private sealed class PlantedByProperty
    {
        /// <summary>
        /// Gets or sets a client, which is the forbidden reference.
        /// </summary>
        public HttpClient? Client { get; set; }
    }

    /// <summary>
    /// A planted type that references the HTTP namespace through a method parameter.
    /// </summary>
    private sealed class PlantedByParameter
    {
        /// <summary>
        /// Takes a client, which is the forbidden reference.
        /// </summary>
        /// <param name="client">The client.</param>
        public void Use(HttpClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
        }
    }

    /// <summary>
    /// A planted type that references the HTTP namespace through a return type.
    /// </summary>
    private sealed class PlantedByReturnType
    {
        /// <summary>
        /// Answers a request message, which is the forbidden reference.
        /// </summary>
        /// <returns>Nothing; the method is never called.</returns>
        public HttpRequestMessage? Make()
        {
            return null;
        }
    }

    /// <summary>
    /// A planted type that references nothing forbidden.
    /// </summary>
    private sealed class PlantedClean
    {
        /// <summary>
        /// Gets or sets a plain text.
        /// </summary>
        public string? Text { get; set; }
    }
}
