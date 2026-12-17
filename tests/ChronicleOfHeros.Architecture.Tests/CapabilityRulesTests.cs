using System.Reflection;
using System.Runtime.CompilerServices;

using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

using ChronicleOfHeros.Architecture.Tests.CodeModels;

using Type = System.Type;

namespace ChronicleOfHeros.Architecture.Tests;

/// <summary>
/// Verifies the capability reference direction, internal layers, and public surfaces of ADR 0007 and
/// CODING_STANDARDS.md § Capability architecture, for every capability in the solution.
/// </summary>
public sealed class CapabilityRulesTests
{
    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure", "DependencyInjection"];

    // Public composition option types of a capability implementation, by full name, each with the reason it must be public.
    private static readonly Dictionary<string, string> CompositionOptionTypes = new(StringComparer.Ordinal);

    // Public framework-convention types of a capability implementation, by full name. Each entry requires an ADR (ADR 0007).
    private static readonly string[] FrameworkConventionTypes = [];

#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>
    /// Verifies that each capability has one implementation, referenced only by executable hosts and its own tests.
    /// </summary>
    [Fact]
    public void Consumers_reference_capabilities_only_through_contracts()
    {
        Assert.NotEmpty(CapabilityModel.All);
        HashSet<string> hosts = new(SolutionProjects.All.Where(project => project.IsExecutableHost).Select(project => project.Name), StringComparer.Ordinal);

        Assert.Empty(CapabilityModel.ReferenceDirectionViolations(CapabilityModel.All, SolutionProjects.References().Edges, hosts));
    }

    /// <summary>
    /// Verifies that every implementation type belongs to one of the four internal layers.
    /// </summary>
    [Fact]
    public void Implementation_types_belong_to_an_internal_layer() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability => ImplementationTypes(capability)
            .Where(type => !Layers.Any(layer => IsIn(type, $"{capability.Implementation}.{layer}")))
            .Select(type => $"{type.FullName} is in none of the {string.Join(", ", Layers)} layers.")));

    /// <summary>
    /// Verifies that Domain depends on no framework and no other internal layer.
    /// </summary>
    [Fact]
    public void Domain_depends_only_on_itself_and_the_base_class_library() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability => DependencyViolations(
            LayerTypes(capability, "Domain"),
            target => IsIn(target, "System") || IsIn(target, $"{capability.Implementation}.Domain"))));

    /// <summary>
    /// Verifies that Application depends only on Domain, the capability contracts, and the ports it owns.
    /// </summary>
    [Fact]
    public void Application_depends_only_on_domain_contracts_and_its_own_ports() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability => DependencyViolations(
            LayerTypes(capability, "Application"),
            target => IsIn(target, "System")
                || IsIn(target, capability.Contracts)
                || IsIn(target, $"{capability.Implementation}.Domain")
                || IsIn(target, $"{capability.Implementation}.Application"))));

    /// <summary>
    /// Verifies that Infrastructure implements every Application port.
    /// </summary>
    [Fact]
    public void Infrastructure_implements_every_application_port() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability =>
        {
            Type[] types = SolutionProjects.Named(capability.Implementation).LoadAssembly().GetTypes();
            string infrastructure = $"{capability.Implementation}.Infrastructure";
            return types
                .Where(type => type.IsInterface && type.Namespace == $"{capability.Implementation}.Application")
                .Where(port => !types.Any(type => !type.IsInterface
                    && (type.Namespace == infrastructure || type.Namespace?.StartsWith(infrastructure + ".", StringComparison.Ordinal) == true)
                    && port.IsAssignableFrom(type)))
                .Select(port => $"port {port.FullName} has no implementation in {infrastructure}.");
        }));

    /// <summary>
    /// Verifies that DependencyInjection is the sole assembly point: no other layer or the contracts depend on it.
    /// </summary>
    [Fact]
    public void Only_dependency_injection_depends_on_dependency_injection() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability =>
        {
            string registration = $"{capability.Implementation}.DependencyInjection";
            return DependencyViolations(
                Types(capability).Where(type => !IsIn(type, registration)),
                target => !IsIn(target, registration));
        }));

    /// <summary>
    /// Verifies that an implementation's public types are its one registration class, allowlisted composition options
    /// that the registration API takes as <c>Action&lt;TOptions&gt;</c>, and allowlisted framework-convention types.
    /// </summary>
    [Fact]
    public void Implementation_exposes_only_its_registration_api_and_composition_options() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability =>
        {
            string registration = $"{capability.Implementation}.DependencyInjection";
            Type[] exported = [.. SolutionProjects.Named(capability.Implementation).LoadAssembly().GetExportedTypes().Where(type => !type.IsNested)];
            Type[] registrationClasses = [.. exported.Where(type => type.Namespace == registration && type is { IsClass: true, IsAbstract: true, IsSealed: true })];
            HashSet<Type> configuredOptions = [.. registrationClasses
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .SelectMany(method => method.GetParameters())
                .Select(parameter => parameter.ParameterType)
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Action<>))
                .Select(type => type.GetGenericArguments()[0])];
            Type[] options = [.. exported.Where(type => CompositionOptionTypes.ContainsKey(type.FullName!))];
            IEnumerable<string> violations = exported
                .Except(registrationClasses)
                .Except(options)
                .Where(type => !FrameworkConventionTypes.Contains(type.FullName))
                .Select(type => $"{type.FullName} is public; only the registration API and allowlisted composition options may be.")
                .Concat(options
                    .Where(type => type.Namespace != registration
                        || type is not { IsClass: true, IsAbstract: false, IsSealed: true }
                        || !configuredOptions.Contains(type))
                    .Select(type => $"{type.FullName} must be a sealed class in {registration} that the registration API takes as Action<{type.Name}>."));
            return registrationClasses.Length == 1
                ? violations
                : violations.Append($"{capability.Implementation} has {registrationClasses.Length} public registration classes; exactly one is required.");
        }));

    /// <summary>
    /// Verifies that every allowlisted composition option type is still a public type of a capability implementation.
    /// </summary>
    [Fact]
    public void Composition_option_allowlist_has_no_stale_entries()
    {
        HashSet<string> exported = new(CapabilityModel.All
            .SelectMany(capability => SolutionProjects.Named(capability.Implementation).LoadAssembly().GetExportedTypes())
            .Select(type => type.FullName!), StringComparer.Ordinal);

        Assert.DoesNotContain(CompositionOptionTypes.Keys, name => !exported.Contains(name));
    }

    /// <summary>
    /// Verifies that every public registration method is named <c>Add&lt;Implementation&gt;&lt;Capability&gt;</c> after the
    /// implementation it installs, for example <c>AddKeycloakAccountManagement</c>.
    /// </summary>
    [Fact]
    public void Registration_methods_are_named_for_their_implementation() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability =>
        {
            string registration = $"{capability.Implementation}.DependencyInjection";
            string qualifier = capability.Implementation[$"ChronicleOfHeros.{capability.Name}".Length..]
                .Replace(".", string.Empty, StringComparison.Ordinal);
            string expected = $"Add{qualifier}{capability.Name}";
            return SolutionProjects.Named(capability.Implementation).LoadAssembly().GetExportedTypes()
                .Where(type => !type.IsNested && type.Namespace == registration && type is { IsClass: true, IsAbstract: true, IsSealed: true })
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(method => !method.IsSpecialName && method.Name != expected)
                .Select(method => $"{method.DeclaringType!.FullName}.{method.Name} must be named {expected}.");
        }));

    /// <summary>
    /// Verifies that contracts contain only public interfaces and DTOs (records and enums).
    /// </summary>
    [Fact]
    public void Contracts_contain_only_public_interfaces_and_dtos() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability => SolutionProjects.Named(capability.Contracts).LoadAssembly().GetTypes()
            .Where(type => !type.IsNested && !type.IsDefined(typeof(CompilerGeneratedAttribute)) && !type.Name.Contains('<', StringComparison.Ordinal))
            .Where(type => !type.IsPublic || !(type.IsInterface || type.IsEnum || IsRecord(type)))
            .Select(type => $"{type.FullName} must be a public interface, record, or enum.")));

    /// <summary>
    /// Verifies that contracts are transport-neutral: they depend only on themselves and the base class library.
    /// </summary>
    [Fact]
    public void Contracts_depend_only_on_themselves_and_the_base_class_library() =>
        Assert.Empty(CapabilityModel.All.SelectMany(capability => DependencyViolations(
            ContractTypes(capability),
            target => IsIn(target, "System") || IsIn(target, capability.Contracts))));

    /// <summary>
    /// Verifies that no capability assembly exposes its internals with <see cref="InternalsVisibleToAttribute"/>.
    /// </summary>
    [Fact]
    public void Capabilities_do_not_expose_internals() =>
        Assert.Empty(CapabilityModel.All
            .SelectMany(capability => new[] { capability.Contracts }.Concat(capability.Implementations))
            .Where(project => SolutionProjects.Named(project).LoadAssembly().GetCustomAttributes<InternalsVisibleToAttribute>().Any())
            .Select(project => $"{project} declares InternalsVisibleTo."));

#pragma warning restore CA1707 // Identifiers should not contain underscores

    private static readonly Lazy<ArchUnitNET.Domain.Architecture> Architecture = new(() => new ArchLoader()
        .LoadAssemblies([.. CapabilityModel.All
            .SelectMany(capability => new[] { capability.Contracts }.Concat(capability.Implementations))
            .Select(project => SolutionProjects.Named(project).LoadAssembly())])
        .Build());

    private static IEnumerable<IType> Types(Capability capability) =>
        ContractTypes(capability).Concat(ImplementationTypes(capability));

    private static IEnumerable<IType> ContractTypes(Capability capability) => AssemblyTypes(capability.Contracts);

    private static IEnumerable<IType> ImplementationTypes(Capability capability) => AssemblyTypes(capability.Implementation);

    private static IEnumerable<IType> LayerTypes(Capability capability, string layer) =>
        ImplementationTypes(capability).Where(type => IsIn(type, $"{capability.Implementation}.{layer}"));

    private static IEnumerable<IType> AssemblyTypes(string assembly) =>
        Architecture.Value.Types
            .Where(type => type.Assembly.Name == assembly)
            .Where(type => !(CapabilityLayerModel.IsCompilerGenerated(type) && !type.IsNested));

    private static IEnumerable<string> DependencyViolations(IEnumerable<IType> types, Func<IType, bool> isAllowed) =>
        types
            .SelectMany(type => type.Dependencies
                .Select(dependency => dependency.Target)
                .Where(target => target is not GenericParameter && !isAllowed(target))
                .Select(target => $"{type.FullName} depends on {target.FullName}."))
            .Distinct(StringComparer.Ordinal);

    private static bool IsIn(IType type, string ns) =>
        type.Namespace.FullName == ns || type.Namespace.FullName.StartsWith(ns + ".", StringComparison.Ordinal);

    private static bool IsRecord(Type type) =>
        type.IsClass
            ? type.GetMethod("<Clone>$") is not null
            : type.IsValueType
                && type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { } printMembers
                && printMembers.IsDefined(typeof(CompilerGeneratedAttribute));
}
