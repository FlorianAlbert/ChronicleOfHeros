using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ChronicleOfHeros.Architecture.Tests.CodeModels;

/// <summary>
/// Checks that a host calls a capability's registration API exactly once, from its <c>Program.cs</c> composition root.
/// </summary>
internal static class RegistrationCallModel
{
    /// <summary>
    /// Returns the violations in a host's source files, given as pairs of repository-relative path and text.
    /// </summary>
    /// <param name="programPath">The repository-relative path of the host's <c>Program.cs</c>.</param>
    /// <param name="files">The host's source files.</param>
    /// <param name="capability">The capability name used in messages.</param>
    /// <param name="registrationMethods">The names of the capability's public registration methods.</param>
    internal static IReadOnlyList<string> Violations(
        string programPath,
        IEnumerable<(string Path, string Source)> files,
        string capability,
        IReadOnlySet<string> registrationMethods)
    {
        List<string> violations = [];
        List<(string Path, InvocationExpressionSyntax Call)> calls = [];
        foreach ((string path, string source) in files)
        {
            calls.AddRange(CSharpSource.Parse(path, source, violations)
                .DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Where(invocation => invocation.Expression is MemberAccessExpressionSyntax access
                    && registrationMethods.Contains(access.Name.Identifier.ValueText))
                .Select(invocation => (path, invocation)));
        }

        violations.AddRange(calls
            .Where(call => call.Path != programPath)
            .Select(call => $"{call.Path}:{call.Call.Line}: only {programPath} may register the {capability} capability."));
        if (calls.Count != 1)
        {
            violations.Add($"{programPath}: the {capability} capability is registered {calls.Count} times; exactly one registration call is required.");
        }

        return violations;
    }
}
