using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Spectre.Console;
using MauiGraph.Graph.Models;

namespace MauiGraph.Analysis;

/// <summary>
/// Extracts type information from a .NET solution using Roslyn.
/// </summary>
public class RoslynExtractor
{
    private static readonly string[] SkipNamespacePrefixes = ["System", "Microsoft"];

    /// <summary>
    /// Extracts all types from the solution using project paths from the .sln file.
    /// </summary>
    /// <param name="solutionPath">Path to the .sln file.</param>
    /// <returns>List of extracted TypeNode instances.</returns>
    public async Task<List<TypeNode>> ExtractAsync(string solutionPath)
    {
        var allNodes = new List<TypeNode>();
        var diagnostics = new List<string>();
        var solutionDir = Path.GetDirectoryName(solutionPath) ?? "";

        // Parse project list directly from .sln - this is the authoritative source
        var projectMap = ParseProjectsFromSln(solutionPath, solutionDir);

        foreach (var (projectName, csprojPath) in projectMap)
        {
            // Skip test projects
            if (projectName.Contains("Tests", StringComparison.OrdinalIgnoreCase) ||
                projectName.Contains("Test.", StringComparison.OrdinalIgnoreCase))
                continue;

            var projectDir = Path.GetDirectoryName(csprojPath);
            if (projectDir == null || !Directory.Exists(projectDir))
            {
                diagnostics.Add($"Project directory not found for {projectName}: {csprojPath}");
                continue;
            }

            var csFiles = Directory.GetFiles(projectDir, "*.cs", SearchOption.AllDirectories)
                .Where(f =>
                    !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) &&
                    !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) &&
                    !f.Contains(Path.AltDirectorySeparatorChar + "bin" + Path.AltDirectorySeparatorChar) &&
                    !f.Contains(Path.AltDirectorySeparatorChar + "obj" + Path.AltDirectorySeparatorChar))
                .ToList();

            foreach (var file in csFiles)
            {
                try
                {
                    var code = File.ReadAllText(file);
                    var tree = CSharpSyntaxTree.ParseText(code);
                    var root = tree.GetRoot() as CompilationUnitSyntax;
                    if (root == null) continue;

                    var walker = new TypeDeclarationWalker(projectName, file);
                    walker.Visit(root);
                    allNodes.AddRange(walker.ExtractedNodes);
                }
                catch (Exception ex)
                {
                    diagnostics.Add($"Error parsing {file}: {ex.Message}");
                }
            }
        }

        if (diagnostics.Count > 0)
            AnsiConsole.MarkupLine($"[yellow]⚠ {diagnostics.Count} parsing diagnostic(s)[/]");

        await Task.CompletedTask;
        return allNodes;
    }

    /// <summary>
    /// Parses all project entries from a .sln file.
    /// Returns a dictionary of project name -> absolute .csproj path.
    /// Skips solution folders (no .csproj extension).
    /// </summary>
    private static Dictionary<string, string> ParseProjectsFromSln(string solutionPath, string solutionDir)
    {
        var projects = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var line in File.ReadAllLines(solutionPath))
            {
                if (!line.TrimStart().StartsWith("Project(")) continue;

                var match = System.Text.RegularExpressions.Regex.Match(
                    line,
                    @"Project\(""[^""]+""\)\s*=\s*""([^""]+)"",\s*""([^""]+)""");

                if (!match.Success) continue;

                var projectName = match.Groups[1].Value.Trim();
                var relativePath = match.Groups[2].Value.Trim();

                // Skip solution folders and non-.csproj entries
                if (!relativePath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                    continue;

                var normalizedRelativePath = relativePath
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar);
                var fullPath = Path.GetFullPath(Path.Combine(solutionDir, normalizedRelativePath));
                if (File.Exists(fullPath))
                    projects[projectName] = fullPath;
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[yellow]⚠ Could not parse .sln project list: {ex.Message}[/]");
        }

        return projects;
    }
}

/// <summary>
/// Walks the syntax tree to extract type declarations.
/// </summary>
internal class TypeDeclarationWalker : CSharpSyntaxWalker
{
    private readonly string _projectName;
    private readonly string _filePath;

    public List<TypeNode> ExtractedNodes { get; } = [];

    public TypeDeclarationWalker(string projectName, string filePath)
    {
        _projectName = projectName;
        _filePath = filePath;
    }

    public override void VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        ExtractTypeInfo(node);
        base.VisitClassDeclaration(node);
    }

    public override void VisitInterfaceDeclaration(InterfaceDeclarationSyntax node)
    {
        ExtractTypeInfo(node);
        base.VisitInterfaceDeclaration(node);
    }

    public override void VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        ExtractTypeInfo(node);
        base.VisitRecordDeclaration(node);
    }

    public override void VisitEnumDeclaration(EnumDeclarationSyntax node)
    {
        var name = node.Identifier.Text;
        var ns = GetNamespace(node);
        var fqn = string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";

        var typeNode = new TypeNode
        {
            FullyQualifiedName = fqn,
            ShortName = name,
            Project = _projectName,
            Namespace = ns,
            Kind = NodeKind.Enum,
            FilePath = _filePath,
            Implements = [],
            InheritsFrom = [],
            ConstructorDependencies = [],
            XmlDocSummary = ExtractXmlDocSummary(node)
        };

        ExtractedNodes.Add(typeNode);
        base.VisitEnumDeclaration(node);
    }

    private void ExtractTypeInfo(TypeDeclarationSyntax node)
    {
        var name = node.Identifier.Text;
        var ns = GetNamespace(node);
        var fqn = string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
        var kind = GetNodeKind(node);

        // Extract interfaces
        var implements = node.BaseList?.Types
            .Where(t => IsInterface(t.Type))
            .Select(t => ExtractTypeName(t.Type))
            .Where(t => t != null)
            .Cast<string>()
            .ToList() ?? [];

        // Extract base type (excluding interfaces and object)
        var inheritsFrom = node.BaseList?.Types
            .Where(t => !IsInterface(t.Type) && !IsObject(t.Type))
            .Select(t => ExtractTypeName(t.Type))
            .Where(t => t != null)
            .Cast<string>()
            .ToList() ?? [];

        // Extract constructor dependencies
        var constructorDeps = ExtractConstructorDependencies(node);

        var typeNode = new TypeNode
        {
            FullyQualifiedName = fqn,
            ShortName = name,
            Project = _projectName,
            Namespace = ns,
            Kind = kind,
            FilePath = _filePath,
            Implements = implements,
            InheritsFrom = inheritsFrom,
            ConstructorDependencies = constructorDeps,
            XmlDocSummary = ExtractXmlDocSummary(node)
        };

        ExtractedNodes.Add(typeNode);
    }

    private List<string> ExtractConstructorDependencies(TypeDeclarationSyntax node)
    {
        var deps = new List<string>();

        // Check for primary constructor (parameters after class name)
        if (node.ParameterList != null)
        {
            foreach (var param in node.ParameterList.Parameters)
            {
                var paramType = ExtractTypeName(param.Type);
                if (paramType != null && !ShouldSkipNamespace(paramType))
                {
                    deps.Add(paramType);
                }
            }
        }

        // Also check for explicit constructors
        var constructors = node.Members.OfType<ConstructorDeclarationSyntax>();
        if (!deps.Any())
        {
            foreach (var constructor in constructors)
            {
                foreach (var param in constructor.ParameterList.Parameters)
                {
                    var paramType = ExtractTypeName(param.Type);
                    if (paramType != null && !ShouldSkipNamespace(paramType))
                    {
                        deps.Add(paramType);
                    }
                }
            }
        }

        return deps;
    }

    private bool ShouldSkipNamespace(string fullyQualifiedName)
    {
        return fullyQualifiedName.StartsWith("global::System.") ||
               fullyQualifiedName.StartsWith("global::Microsoft.") ||
               fullyQualifiedName.StartsWith("System.") ||
               fullyQualifiedName.StartsWith("Microsoft.");
    }

    private string? ExtractTypeName(TypeSyntax? type)
    {
        if (type == null) return null;

        return type switch
        {
            IdentifierNameSyntax ins => ins.Identifier.Text,
            QualifiedNameSyntax qns => qns.ToString(),
            GenericNameSyntax gns => gns.Identifier.Text,
            _ => type.ToString()
        };
    }

    private bool IsInterface(TypeSyntax type)
    {
        // This is a heuristic - interface names conventionally start with I
        var name = ExtractTypeName(type);
        return name?.StartsWith("I") ?? false;
    }

    private bool IsObject(TypeSyntax type)
    {
        var name = ExtractTypeName(type);
        return name == "object" || name == "Object";
    }

    private string GetNamespace(SyntaxNode node)
    {
        var ancestor = node.Parent;
        while (ancestor != null)
        {
            if (ancestor is NamespaceDeclarationSyntax nds)
                return nds.Name.ToString();
            if (ancestor is FileScopedNamespaceDeclarationSyntax fns)
                return fns.Name.ToString();
            ancestor = ancestor.Parent;
        }
        return "";
    }

    private static NodeKind GetNodeKind(TypeDeclarationSyntax node)
    {
        return node switch
        {
            InterfaceDeclarationSyntax => NodeKind.Interface,
            RecordDeclarationSyntax => NodeKind.Record,
            _ => NodeKind.Class
        };
    }

    /// <summary>
    /// Extracts the text content of the XML summary doc comment from syntax trivia.
    /// Works without a semantic model by reading leading trivia directly.
    /// Returns null if no summary comment is found.
    /// </summary>
    private static string? ExtractXmlDocSummary(SyntaxNode node)
    {
        var trivia = node.GetLeadingTrivia()
            .FirstOrDefault(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                              || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));

        if (trivia == default) return null;

        var xml = trivia.ToString();
        if (string.IsNullOrWhiteSpace(xml)) return null;

        // Extract content between <summary> and </summary>
        var start = xml.IndexOf("<summary>", StringComparison.OrdinalIgnoreCase);
        var end = xml.IndexOf("</summary>", StringComparison.OrdinalIgnoreCase);

        if (start < 0 || end < 0 || end <= start) return null;

        var raw = xml.Substring(start + "<summary>".Length, end - start - "<summary>".Length);

        // Strip leading /// and whitespace from each line
        var lines = raw.Split('\n')
            .Select(l => l.TrimStart().TrimStart('/').Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l));

        var summary = string.Join(" ", lines).Trim();
        return string.IsNullOrWhiteSpace(summary) ? null : summary;
    }
}
