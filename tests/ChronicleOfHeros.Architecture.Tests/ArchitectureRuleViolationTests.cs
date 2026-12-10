using ChronicleOfHeros.Architecture.Tests.CodeModels;

namespace ChronicleOfHeros.Architecture.Tests;

/// <summary>
/// Proves the capability, composition-root, and endpoint-adapter rules detect violations in synthetic inputs.
/// </summary>
public sealed class ArchitectureRuleViolationTests
{
#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>
    /// Verifies that a consumer referencing an implementation is reported, while hosts and the implementation's tests are allowed.
    /// </summary>
    [Fact]
    public void Implementation_reference_from_a_consumer_is_reported()
    {
        IReadOnlyList<Capability> capabilities = CapabilityModel.From(
            ["ChronicleOfHeros.Notes.Contracts", "ChronicleOfHeros.Notes.Postgres", "ChronicleOfHeros.Web", "ChronicleOfHeros.Other"]);

        IReadOnlyList<string> violations = CapabilityModel.ReferenceDirectionViolations(
            capabilities,
            [
                ("ChronicleOfHeros.Web", "ChronicleOfHeros.Notes.Postgres"),
                ("ChronicleOfHeros.Notes.Postgres.Tests", "ChronicleOfHeros.Notes.Postgres"),
                ("ChronicleOfHeros.Other", "ChronicleOfHeros.Notes.Contracts"),
                ("ChronicleOfHeros.Other", "ChronicleOfHeros.Notes.Postgres"),
            ],
            new HashSet<string>(["ChronicleOfHeros.Web"], StringComparer.Ordinal));

        string violation = Assert.Single(violations);
        Assert.StartsWith("ChronicleOfHeros.Other references the implementation ChronicleOfHeros.Notes.Postgres", violation, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies that a capability with a second implementation project is reported.
    /// </summary>
    [Fact]
    public void Second_implementation_project_is_reported()
    {
        IReadOnlyList<Capability> capabilities = CapabilityModel.From(
            ["ChronicleOfHeros.Notes.Contracts", "ChronicleOfHeros.Notes.Postgres", "ChronicleOfHeros.Notes"]);

        Assert.Equal(
            ["capability 'Notes' has 2 implementation projects; exactly one is required."],
            CapabilityModel.ReferenceDirectionViolations(capabilities, [], new HashSet<string>(StringComparer.Ordinal)));
    }

    /// <summary>
    /// Verifies that an adapter mapping two endpoints, not resolved from dependency injection, and not registered is reported.
    /// </summary>
    [Fact]
    public void Nonconforming_endpoint_adapter_is_reported()
    {
        const string Source = """
            internal sealed class NotesEndpoint
            {
                internal static void Map(IEndpointRouteBuilder endpoints)
                {
                    endpoints.MapGet("/notes", () => Results.Ok());
                    endpoints.MapPost("/notes", (NotesEndpoint endpoint) => endpoint.Handle());
                }
            }
            """;

        IReadOnlyList<string> violations = EndpointAdapterModel.Violations([("src/Host/NotesEndpoint.cs", Source)]);

        Assert.Equal(
            [
                "src/Host/NotesEndpoint.cs:1: endpoint adapter NotesEndpoint maps 2 endpoints; exactly one is required.",
                "src/Host/NotesEndpoint.cs:5: the handler of NotesEndpoint must receive NotesEndpoint from dependency injection as a lambda parameter.",
                "src/Host/NotesEndpoint.cs:1: endpoint adapter NotesEndpoint is not registered with AddScoped, AddSingleton, AddTransient.",
            ],
            violations);
    }

    /// <summary>
    /// Verifies that an endpoint mapped outside an adapter is reported and a conforming adapter is not.
    /// </summary>
    [Fact]
    public void Endpoint_mapped_outside_an_adapter_is_reported()
    {
        const string Program = """
            builder.Services.AddScoped(_ => new NotesEndpoint());
            app.MapDelete("/notes", () => Results.NoContent());
            """;
        const string Adapter = """
            internal sealed class NotesEndpoint
            {
                internal static void Map(IEndpointRouteBuilder endpoints) =>
                    endpoints.MapGet("/notes", (NotesEndpoint endpoint) => endpoint.Handle());
            }
            """;

        IReadOnlyList<string> violations = EndpointAdapterModel.Violations(
            [("src/Host/Program.cs", Program), ("src/Host/NotesEndpoint.cs", Adapter)]);

        Assert.Equal(["src/Host/Program.cs:2: MapDelete must be called from the static Map method of an endpoint adapter."], violations);
    }

    /// <summary>
    /// Verifies that a registration call outside <c>Program.cs</c>, which also duplicates the registration, is reported.
    /// </summary>
    [Fact]
    public void Registration_outside_Program_is_reported()
    {
        const string Program = "builder.AddNotes(options => options.UsePostgres());";
        const string Extension = """
            internal static class HostExtensions
            {
                internal static void Install(IHostApplicationBuilder builder) => builder.AddNotes(options => options.UsePostgres());
            }
            """;

        IReadOnlyList<string> violations = RegistrationCallModel.Violations(
            "src/Host/Program.cs",
            [("src/Host/Program.cs", Program), ("src/Host/HostExtensions.cs", Extension)],
            "Notes",
            new HashSet<string>(["AddNotes"], StringComparer.Ordinal));

        Assert.Equal(
            [
                "src/Host/HostExtensions.cs:3: only src/Host/Program.cs may register the Notes capability.",
                "src/Host/Program.cs: the Notes capability is registered 2 times; exactly one registration call is required.",
            ],
            violations);
    }

#pragma warning restore CA1707 // Identifiers should not contain underscores
}
