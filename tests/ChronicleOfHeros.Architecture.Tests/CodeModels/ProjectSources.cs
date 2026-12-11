namespace ChronicleOfHeros.Architecture.Tests.CodeModels;

/// <summary>
/// Reads a project's C# source files.
/// </summary>
internal static class ProjectSources
{
    /// <summary>
    /// Returns the repository-relative path and text of every <c>*.cs</c> file under the project's directory, excluding <c>bin</c> and <c>obj</c>.
    /// </summary>
    internal static IReadOnlyList<(string Path, string Source)> Read(SolutionProject project)
    {
        string projectDirectory = project.DirectoryPath;
        return [.. Directory.GetFiles(ArchitectureTestPaths.FromRoot([.. projectDirectory.Split('/')]), "*.cs", SearchOption.AllDirectories)
            .Select(ArchitectureTestPaths.ToRepositoryPath)
            .Where(path => !path[(projectDirectory.Length + 1)..].Split('/').Any(segment => segment is "bin" or "obj"))
            .Order(StringComparer.Ordinal)
            .Select(path => (path, File.ReadAllText(ArchitectureTestPaths.FromRoot([.. path.Split('/')]))))];
    }
}
