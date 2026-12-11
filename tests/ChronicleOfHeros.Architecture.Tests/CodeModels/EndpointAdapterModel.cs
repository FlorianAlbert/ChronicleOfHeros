using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ChronicleOfHeros.Architecture.Tests.CodeModels;

/// <summary>
/// Checks the endpoint-adapter rules of CODING_STANDARDS.md § Registration and composition against the syntax of a host's source.
/// </summary>
/// <remarks>
/// An endpoint adapter is a class whose name ends with <c>Endpoint</c>. It maps exactly one route-and-method operation from its
/// static <c>Map</c> method, its handler lambda receives the adapter from dependency injection, and the host registers it with
/// <c>AddScoped</c>, <c>AddSingleton</c>, or <c>AddTransient</c>. No endpoint is mapped outside an adapter.
/// </remarks>
internal static class EndpointAdapterModel
{
    private const string AdapterSuffix = "Endpoint";

    private static readonly string[] Verbs = ["MapGet", "MapPost", "MapPut", "MapDelete", "MapPatch", "MapMethods"];

    private static readonly string[] Registrations = ["AddScoped", "AddSingleton", "AddTransient"];

    /// <summary>
    /// Returns the rule violations, with file and line, in source files given as pairs of repository-relative path and text.
    /// </summary>
    internal static IReadOnlyList<string> Violations(IEnumerable<(string Path, string Source)> files)
    {
        List<string> violations = [];
        List<(string Path, CompilationUnitSyntax Root)> roots = [.. files.Select(file => (file.Path, CSharpSource.Parse(file.Path, file.Source, violations)))];
        InvocationExpressionSyntax[] registrations = [.. roots
            .SelectMany(file => file.Root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(invocation => Registrations.Contains(InvokedName(invocation)))];

        foreach ((string path, CompilationUnitSyntax root) in roots)
        {
            foreach (InvocationExpressionSyntax mapping in VerbInvocations(root)
                .Where(mapping => AdapterOf(mapping) is null))
            {
                violations.Add($"{path}:{mapping.Line}: {InvokedName(mapping)} must be called from the static Map method of an endpoint adapter.");
            }

            foreach (ClassDeclarationSyntax adapter in root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Where(type => type.Identifier.ValueText.EndsWith(AdapterSuffix, StringComparison.Ordinal)))
            {
                string name = adapter.Identifier.ValueText;
                string location = $"{path}:{adapter.Line}";
                InvocationExpressionSyntax[] mappings = [.. VerbInvocations(adapter)];
                if (mappings.Length != 1)
                {
                    violations.Add($"{location}: endpoint adapter {name} maps {mappings.Length} endpoints; exactly one is required.");
                }

                violations.AddRange(mappings
                    .Where(mapping => !ResolvesAdapter(mapping, name))
                    .Select(mapping => $"{path}:{mapping.Line}: the handler of {name} must receive {name} from dependency injection as a lambda parameter."));
                if (!registrations.Any(registration => Registers(registration, name)))
                {
                    violations.Add($"{location}: endpoint adapter {name} is not registered with {string.Join(", ", Registrations)}.");
                }
            }
        }

        return violations;
    }

    private static IEnumerable<InvocationExpressionSyntax> VerbInvocations(SyntaxNode node) =>
        node.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(invocation => Verbs.Contains(InvokedName(invocation)));

    private static ClassDeclarationSyntax? AdapterOf(InvocationExpressionSyntax mapping) =>
        mapping.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault() is { } method
            && method.Identifier.ValueText == "Map"
            && method.Modifiers.Any(SyntaxKind.StaticKeyword)
            && method.Parent is ClassDeclarationSyntax type
            && type.Identifier.ValueText.EndsWith(AdapterSuffix, StringComparison.Ordinal)
            ? type
            : null;

    private static bool ResolvesAdapter(InvocationExpressionSyntax mapping, string adapter) =>
        mapping.ArgumentList.Arguments
            .Select(argument => argument.Expression)
            .OfType<ParenthesizedLambdaExpressionSyntax>()
            .Any(lambda => lambda.ParameterList.Parameters.Any(parameter => parameter.Type is { } type && LastIdentifier(type) == adapter));

    private static bool Registers(InvocationExpressionSyntax registration, string adapter) =>
        registration.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax generic }
            && generic.TypeArgumentList.Arguments.Any(type => LastIdentifier(type) == adapter)
        || registration.ArgumentList.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Any(creation => LastIdentifier(creation.Type) == adapter);

    private static string? LastIdentifier(TypeSyntax type) => type switch
    {
        SimpleNameSyntax name => name.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => null,
    };

    private static string? InvokedName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => null,
    };
}
