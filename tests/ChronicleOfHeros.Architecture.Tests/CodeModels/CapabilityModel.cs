namespace ChronicleOfHeros.Architecture.Tests.CodeModels;

/// <summary>
/// A capability: the production projects named <c>ChronicleOfHeros.&lt;Name&gt;.Contracts</c> and <c>ChronicleOfHeros.&lt;Name&gt;[.*]</c>.
/// </summary>
/// <param name="Name">The capability name, for example <c>AccountManagement</c>.</param>
/// <param name="Contracts">The contracts project name.</param>
/// <param name="Implementations">The other production project names of the capability.</param>
internal sealed record Capability(string Name, string Contracts, IReadOnlyList<string> Implementations)
{
    /// <summary>
    /// Gets the single implementation project name; the reference-direction rules require exactly one.
    /// </summary>
    internal string Implementation => Implementations.Single();
}

/// <summary>
/// Identifies capabilities and checks the reference direction from ADR 0007 and CODING_STANDARDS.md § Contracts and ownership.
/// </summary>
internal static class CapabilityModel
{
    private const string ProjectPrefix = "ChronicleOfHeros.";
    private const string ContractsSuffix = ".Contracts";

    /// <summary>
    /// Gets the capabilities of the solution's production projects.
    /// </summary>
    internal static IReadOnlyList<Capability> All => From([.. SolutionProjects.Production.Select(project => project.Name)]);

    /// <summary>
    /// Identifies the capabilities among the given production project names.
    /// </summary>
    internal static IReadOnlyList<Capability> From(IReadOnlyCollection<string> productionProjects) =>
        [.. productionProjects
            .Where(name => name.StartsWith(ProjectPrefix, StringComparison.Ordinal) && name.EndsWith(ContractsSuffix, StringComparison.Ordinal))
            .Select(contracts => contracts[ProjectPrefix.Length..^ContractsSuffix.Length])
            .Where(name => !name.Contains('.', StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name => new Capability(
                name,
                ProjectPrefix + name + ContractsSuffix,
                [.. productionProjects
                    .Where(project => project == ProjectPrefix + name || project.StartsWith(ProjectPrefix + name + ".", StringComparison.Ordinal))
                    .Where(project => project != ProjectPrefix + name + ContractsSuffix)
                    .Order(StringComparer.Ordinal)]))];

    /// <summary>
    /// Returns a violation for every capability without exactly one implementation project, and for every reference to an
    /// implementation from a project that is neither an executable host nor the implementation's own test project.
    /// </summary>
    internal static IReadOnlyList<string> ReferenceDirectionViolations(
        IReadOnlyList<Capability> capabilities,
        IEnumerable<(string Source, string Target)> references,
        IReadOnlySet<string> executableHosts)
    {
        List<string> violations = [.. capabilities
            .Where(capability => capability.Implementations.Count != 1)
            .Select(capability => $"capability '{capability.Name}' has {capability.Implementations.Count} implementation projects; exactly one is required.")];
        HashSet<string> implementations = new(capabilities.SelectMany(capability => capability.Implementations), StringComparer.Ordinal);
        violations.AddRange(references
            .Where(reference => implementations.Contains(reference.Target))
            .Where(reference => !executableHosts.Contains(reference.Source) && reference.Source != reference.Target + ".Tests")
            .Select(reference => $"{reference.Source} references the implementation {reference.Target}; only executable hosts and {reference.Target}.Tests may, and consumers use its contracts."));
        return violations;
    }
}
