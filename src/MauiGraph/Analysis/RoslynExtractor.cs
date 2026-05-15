using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Spectre.Console;
using System.Xml.Linq;
using MauiGraph.Graph.Models;

namespace MauiGraph.Analysis;

/// <summary>
/// Extracts type information from a .NET solution using Roslyn.
/// </summary>
public class RoslynExtractor
{
    private static readonly string[] SkipNamespacePrefixes = ["System", "Microsoft"];

    /// <summary>
    /// Extracts all types from the solution asynchronously.
    /// </summary>
    /// <param name="solutionPath">Path to the .sln file.</param>
    /// <returns>List of extracted TypeNode instances.</returns>
    public async Task<List<TypeNode>> ExtractAsync(string solutionPath)
    {
        var allNodes = new List<TypeNode>();
        var diagnostics = new List<string>();
        var solutionDir = Path.GetDirectoryName(solutionPath) ?? "";

        try
        {
            // Find all .cs files under solution directory
            var allCsFiles = Directory.GetFiles(solutionDir, "*.cs", SearchOption.AllDirectories);

            // Group by project (folder structure)
            var filesByProject = allCsFiles
                .Where(f => !f.Contains("/bin/") && !f.Contains("/obj/") && !f.Contains("\\bin\\") && !f.Contains("\\obj\\"))
                .GroupBy(f =>
                {
                    var rel = Path.GetRelativePath(solutionDir, f);
                    var parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    return parts.Length > 0 ? parts[0] : "Unknown";
                });

            foreach (var projectGroup in filesByProject)
            {
                var projectName = projectGroup.Key;

                // Skip test projects
                if (projectName.Contains("Tests") || projectName.Contains("Shared"))
                    continue;

                foreach (var file in projectGroup)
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
        }
        catch (Exception ex)
        {
            diagnostics.Add($"Error processing solution: {ex.Message}");
        }

        // Print diagnostic warnings if any
        if (diagnostics.Count > 0)
        {
            AnsiConsole.MarkupLine($"[yellow]⚠ {diagnostics.Count} parsing diagnostic(s)[/]");
        }

        await Task.CompletedTask;
        return allNodes;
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
            ConstructorDependencies = []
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
            ConstructorDependencies = constructorDeps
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
}
