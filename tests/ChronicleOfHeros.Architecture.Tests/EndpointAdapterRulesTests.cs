using ChronicleOfHeros.Architecture.Tests.CodeModels;

namespace ChronicleOfHeros.Architecture.Tests;

/// <summary>
/// Verifies the endpoint-adapter rules of ADR 0007 and CODING_STANDARDS.md § Registration and composition in every executable host.
/// </summary>
public sealed class EndpointAdapterRulesTests
{
#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>
    /// Verifies that every host endpoint is mapped by its own registered adapter, which its handler resolves from dependency injection.
    /// </summary>
    [Fact]
    public void Host_endpoints_are_mapped_by_registered_adapters_resolved_from_dependency_injection() =>
        Assert.Empty(SolutionProjects.All
            .Where(project => project.IsExecutableHost)
            .SelectMany(host => EndpointAdapterModel.Violations(ProjectSources.Read(host))));

#pragma warning restore CA1707 // Identifiers should not contain underscores
}
