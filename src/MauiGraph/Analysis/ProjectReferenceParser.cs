using System.Xml.Linq;

namespace MauiGraph.Analysis;

/// <summary>
/// Parses project references from .csproj files.
/// </summary>
public class ProjectReferenceParser
{
    /// <summary>
    /// Parses project references from all projects in a solution.
    /// </summary>
    /// <param name="solutionPath">Path to the .sln file.</param>
    /// <returns>Dictionary mapping project name to list of referenced project names.</returns>
    public Dictionary<string, List<string>> ParseProjectReferences(string solutionPath)
    {
        var result = new Dictionary<string, List<string>>();
        var solutionDir = Path.GetDirectoryName(solutionPath) ?? "";

        try
        {
            var slnContent = File.ReadAllText(solutionPath);
            var projectPaths = ExtractProjectPathsFromSln(slnContent, solutionDir);

            foreach (var (projectName, projectPath) in projectPaths)
            {
                var references = ParseReferencesFromCsproj(projectPath);
                result[projectName] = references;
            }
        }
        catch
        {
            // If parsing fails, return empty result
        }

        return result;
    }

    private Dictionary<string, string> ExtractProjectPathsFromSln(string slnContent, string solutionDir)
    {
        var projects = new Dictionary<string, string>();

        foreach (var line in slnContent.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("Project("))
            {
                // Parse: Project("{guid}") = "ProjectName", "Path\To\Project.csproj", "{guid}"
                var match = System.Text.RegularExpressions.Regex.Match(
                    line,
                    @"Project\(.*?\)\s*=\s*""([^""]+)"",\s*""([^""]+)""");

                if (match.Success)
                {
                    var projectName = match.Groups[1].Value;
                    var projectPath = match.Groups[2].Value;
                    var fullPath = Path.Combine(solutionDir, projectPath);
                    if (File.Exists(fullPath))
                    {
                        projects[projectName] = fullPath;
                    }
                }
            }
        }

        return projects;
    }

    private List<string> ParseReferencesFromCsproj(string csprojPath)
    {
        var references = new List<string>();

        try
        {
            var doc = XDocument.Load(csprojPath);
            var ns = doc.Root?.Name.NamespaceName ?? "";

            foreach (var projRef in doc.Descendants(XName.Get("ProjectReference", ns)))
            {
                var include = projRef.Attribute("Include")?.Value;
                if (!string.IsNullOrEmpty(include))
                {
                    // Extract project name from path (e.g., "..\Other\Other.csproj" -> "Other")
                    var projectName = Path.GetFileNameWithoutExtension(include);
                    references.Add(projectName);
                }
            }
        }
        catch
        {
            // If parsing fails, return empty list
        }

        return references;
    }
}
