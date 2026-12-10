using System.Reflection;

using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

using ChronicleOfHeros.Architecture.Tests.CodeModels;

namespace ChronicleOfHeros.Architecture.Tests;

/// <summary>
/// Verifies that host composition roots alone install capabilities, per ADR 0007 and CODING_STANDARDS.md § Registration and composition.
/// </summary>
public sealed class CompositionRootRulesTests
{
#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>
    /// Verifies that, outside the capabilities themselves, only a host's <c>Program</c> uses capability implementation types.
    /// </summary>
    [Fact]
    public void Only_host_Program_uses_capability_implementations()
    {
        HashSet<string> implementations = new(CapabilityModel.All.SelectMany(capability => capability.Implementations), StringComparer.Ordinal);
        HashSet<string> capabilityProjects = new(
            CapabilityModel.All.SelectMany(capability => capability.Implementations.Append(capability.Contracts)),
            StringComparer.Ordinal);
        SolutionProject[] consumers = [.. SolutionProjects.Production.Where(project => !capabilityProjects.Contains(project.Name))];
        HashSet<string> consumerNames = new(consumers.Select(project => project.Name), StringComparer.Ordinal);
        ArchUnitNET.Domain.Architecture architecture = new ArchLoader()
            .LoadAssemblies([.. consumers.Concat(implementations.Select(SolutionProjects.Named)).Select(project => project.LoadAssembly())])
            .Build();

        Assert.Empty(architecture.Types
            .Where(type => consumerNames.Contains(type.Assembly.Name) && OutermostName(type) != "Program")
            .SelectMany(type => type.Dependencies
                .Select(dependency => dependency.Target)
                .Where(target => implementations.Contains(target.Assembly.Name))
                .Select(target => $"{type.FullName} uses {target.FullName}; only a host's Program may use a capability implementation.")
            .Distinct(StringComparer.Ordinal)));
    }

    /// <summary>
    /// Verifies that each host calls the registration API of every capability implementation it references exactly once, from <c>Program.cs</c>.
    /// </summary>
    [Fact]
    public void Hosts_register_each_installed_capability_once_from_Program()
    {
        Dictionary<string, Capability> capabilityByImplementation = CapabilityModel.All
            .SelectMany(capability => capability.Implementations.Select(implementation => (implementation, capability)))
            .ToDictionary(pair => pair.implementation, pair => pair.capability, StringComparer.Ordinal);
        (SolutionProject Host, string Implementation)[] installations = [.. SolutionProjects.All
            .Where(project => project.IsExecutableHost)
            .SelectMany(host => SolutionProjects.References().Edges
                .Where(edge => edge.Source == host.Name && capabilityByImplementation.ContainsKey(edge.Target))
                .Select(edge => (host, edge.Target)))];

        Assert.NotEmpty(installations);
        Assert.Empty(installations.SelectMany(installation => RegistrationCallModel.Violations(
            installation.Host.DirectoryPath + "/Program.cs",
            ProjectSources.Read(installation.Host),
            capabilityByImplementation[installation.Implementation].Name,
            RegistrationMethods(installation.Implementation))));
    }

#pragma warning restore CA1707 // Identifiers should not contain underscores

    private static HashSet<string> RegistrationMethods(string implementation) =>
        new(SolutionProjects.Named(implementation).LoadAssembly().GetExportedTypes()
            .Where(type => !type.IsNested && type is { IsClass: true, IsAbstract: true, IsSealed: true })
            .Where(type => type.Namespace == $"{implementation}.DependencyInjection")
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(method => method.Name),
            StringComparer.Ordinal);

    // Nested types, including compiler-generated closures, belong to their outermost declaring type.
    private static string OutermostName(IType type) => type.FullName.Split('+', '/')[0];
}
