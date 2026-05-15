using System.Text;
using MauiGraph.Config;
using MauiGraph.Graph;
using MauiGraph.Graph.Models;

namespace MauiGraph.Reporting;

/// <summary>
/// Generates a structured Markdown knowledge graph report.
/// </summary>
public class MarkdownReporter
{
    private readonly SolutionGraph _graph;
    private readonly MauiGraphConfig _config;
    private readonly bool _skipLlm;

    /// <summary>
    /// Initializes a new instance of the MarkdownReporter class.
    /// </summary>
    /// <param name="graph">The solution graph to report on.</param>
    /// <param name="config">The MauiGraph configuration.</param>
    /// <param name="skipLlm">Whether LLM enrichment was skipped.</param>
    public MarkdownReporter(SolutionGraph graph, MauiGraphConfig config, bool skipLlm)
    {
        _graph = graph;
        _config = config;
        _skipLlm = skipLlm;
    }

    /// <summary>
    /// Writes the report to the specified output path.
    /// </summary>
    /// <param name="outputPath">Full file path for the report.</param>
    public void Write(string outputPath)
    {
        var sb = new StringBuilder();

        WriteSection1_Header(sb);
        WriteSection2_ProjectDependencyTree(sb);
        WriteSection3_GodNodes(sb);
        WriteSection4_InterfaceImplementationMap(sb);
        WriteSection5_Clusters(sb);
        WriteSection6_SurprisingConnections(sb);
        WriteSection7_FullTypeIndex(sb);
        WriteSection8_AnomalyWarnings(sb);

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
    }

    // Short display name: qualified with namespace segment when short name clashes across types
    private string DisplayName(TypeNode node, HashSet<string> ambiguousShortNames)
    {
        if (!ambiguousShortNames.Contains(node.ShortName))
            return node.ShortName;
        var ns = node.Namespace?.Split('.').LastOrDefault();
        return string.IsNullOrEmpty(ns) ? $"{node.ShortName} [{node.Project}]" : $"{node.ShortName} [{ns}]";
    }

    private HashSet<string> GetAmbiguousShortNames(IEnumerable<TypeNode> nodes)
    {
        return nodes
            .GroupBy(n => n.ShortName)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();
    }

    private void WriteSection1_Header(StringBuilder sb)
    {
        sb.AppendLine("# MauiGraph Report");
        sb.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC");
        sb.AppendLine();

        if (_skipLlm || string.IsNullOrWhiteSpace(_config.AnthropicApiKey))
        {
            sb.AppendLine("> **Note:** LLM enrichment was skipped. Add your `AnthropicApiKey` to `.mauigraph/config.json` and re-run for semantic summaries.");
            sb.AppendLine();
        }

        var projectCount = _graph.Nodes.Select(n => n.Project).Distinct().Count();
        var interfaceCount = _graph.Nodes.Count(n => n.Kind == NodeKind.Interface);
        var classCount = _graph.Nodes.Count(n => n.Kind == NodeKind.Class);
        var recordCount = _graph.Nodes.Count(n => n.Kind == NodeKind.Record);

        sb.AppendLine("## Summary");
        sb.AppendLine("| Metric | Count |");
        sb.AppendLine("|--------|-------|");
        sb.AppendLine($"| Projects | {projectCount} |");
        sb.AppendLine($"| Total Types | {_graph.Nodes.Count} |");
        sb.AppendLine($"| Interfaces | {interfaceCount} |");
        sb.AppendLine($"| Classes | {classCount} |");
        sb.AppendLine($"| Records | {recordCount} |");
        sb.AppendLine($"| Relationships | {_graph.Edges.Count} |");
        sb.AppendLine($"| Clusters | {_graph.Clusters.Count} |");
        sb.AppendLine();
    }

    private void WriteSection2_ProjectDependencyTree(StringBuilder sb)
    {
        sb.AppendLine("## Project Dependency Tree");

        if (_graph.ProjectDependencies.Count == 0)
        {
            sb.AppendLine("_No project dependencies found._");
            sb.AppendLine();
            return;
        }

        // List all projects, including those with no outgoing deps
        var allProjects = _graph.Nodes.Select(n => n.Project).Distinct().OrderBy(p => p).ToList();
        foreach (var project in allProjects)
        {
            _graph.ProjectDependencies.TryGetValue(project, out var deps);
            sb.AppendLine($"- **{project}**");
            if (deps == null || deps.Count == 0)
                sb.AppendLine("  - _(no outgoing dependencies)_");
            else
                foreach (var dep in deps.OrderBy(d => d))
                    sb.AppendLine($"  - → {dep}");
        }

        sb.AppendLine();
    }

    private void WriteSection3_GodNodes(StringBuilder sb)
    {
        sb.AppendLine("## God Nodes (most connected types)");
        sb.AppendLine("These types have the highest number of connections and are central to the architecture.");
        sb.AppendLine();

        if (_graph.GodNodes.Count == 0)
        {
            sb.AppendLine("_No god nodes found (no type has 5+ connections)._");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Type | Kind | Project | Connections | Role |");
        sb.AppendLine("|------|------|---------|-------------|------|");

        foreach (var node in _graph.GodNodes.Take(10))
        {
            var degree = GraphBuilder.GetDegree(_graph, node);
            var role = node.ArchitecturalRole ?? "—";
            sb.AppendLine($"| {node.ShortName} | {node.Kind} | {node.Project} | {degree} | {role} |");
        }

        sb.AppendLine();

        // 3b: Semantic summaries (populated after LLM enrichment)
        var enriched = _graph.GodNodes.Where(n => !string.IsNullOrEmpty(n.LlmSummary)).ToList();
        if (enriched.Count > 0)
        {
            sb.AppendLine("## Semantic Summaries");

            foreach (var node in enriched)
            {
                sb.AppendLine($"### {node.ShortName} ({node.Kind} · {node.Project})");
                if (!string.IsNullOrEmpty(node.ArchitecturalRole))
                    sb.AppendLine($"**Role:** {node.ArchitecturalRole}");
                if (!string.IsNullOrEmpty(node.LlmSummary))
                    sb.AppendLine($"\n**Summary:** {node.LlmSummary}");
                sb.AppendLine();
            }
        }
    }

    private void WriteSection4_InterfaceImplementationMap(StringBuilder sb)
    {
        sb.AppendLine("## Interface → Implementation Map");

        var implementsEdges = _graph.Edges.Where(e => e.Kind == EdgeKind.Implements).ToList();

        if (implementsEdges.Count == 0)
        {
            sb.AppendLine("_No interface implementations found._");
            sb.AppendLine();
            return;
        }

        var ambiguous = GetAmbiguousShortNames(_graph.Nodes);

        sb.AppendLine("| Interface | Implementations |");
        sb.AppendLine("|-----------|----------------|");

        var grouped = implementsEdges
            .GroupBy(e => e.Target)
            .OrderBy(g => g.Key.ShortName);

        foreach (var group in grouped)
        {
            // Deduplicate implementations that differ only by platform (same short name + same project)
            var distinct = group
                .GroupBy(e => (e.Source.ShortName, e.Source.Project))
                .Select(g => g.First())
                .ToList();
            var implementations = string.Join(", ", distinct.Select(e => DisplayName(e.Source, ambiguous)));
            sb.AppendLine($"| {DisplayName(group.Key, ambiguous)} | {implementations} |");
        }

        sb.AppendLine();
    }

    private void WriteSection5_Clusters(StringBuilder sb)
    {
        sb.AppendLine("## Clusters");

        if (_graph.Clusters.Count == 0)
        {
            sb.AppendLine("_No clusters found._");
            sb.AppendLine();
            return;
        }

        var ambiguous = GetAmbiguousShortNames(_graph.Nodes);

        foreach (var (clusterName, nodes) in _graph.Clusters.OrderBy(kv => kv.Key))
        {
            // Deduplicate: collapse platform twins (same short name + namespace + project) to one row
            var deduped = nodes
                .GroupBy(n => (n.ShortName, n.Namespace, n.Project))
                .Select(g => g.First())
                .OrderBy(n => n.Kind).ThenBy(n => n.ShortName)
                .ToList();

            var dupeCount = nodes.Count - deduped.Count;
            var suffix = dupeCount > 0 ? $" _(+{dupeCount} platform duplicate{(dupeCount > 1 ? "s" : "")} collapsed)_" : "";

            sb.AppendLine($"### {clusterName} ({deduped.Count} types){suffix}");
            sb.AppendLine("| Type | Kind | Implements |");
            sb.AppendLine("|------|------|------------|");

            foreach (var node in deduped)
            {
                var implements = node.Implements.Count > 0
                    ? string.Join(", ", node.Implements.Select(i => i.Split('.').Last()))
                    : "—";
                sb.AppendLine($"| {DisplayName(node, ambiguous)} | {node.Kind} | {implements} |");
            }

            sb.AppendLine();
        }
    }

    private void WriteSection6_SurprisingConnections(StringBuilder sb)
    {
        sb.AppendLine("## Surprising Connections (cross-project dependencies)");
        sb.AppendLine("These constructor dependencies span project boundaries.");
        sb.AppendLine();

        if (_graph.SurprisingEdges.Count == 0)
        {
            sb.AppendLine("_No cross-project constructor dependencies found._");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| From | Project | → | To | Project |");
        sb.AppendLine("|------|---------|---|-----|---------|");

        foreach (var edge in _graph.SurprisingEdges.OrderBy(e => e.Source.Project).ThenBy(e => e.Source.ShortName))
        {
            sb.AppendLine($"| {edge.Source.ShortName} | {edge.Source.Project} | | {edge.Target.ShortName} | {edge.Target.Project} |");
        }

        sb.AppendLine();
    }

    private void WriteSection7_FullTypeIndex(StringBuilder sb)
    {
        sb.AppendLine("## Full Type Index");

        var hasLlmSummaries = _graph.Nodes.Any(n => !string.IsNullOrEmpty(n.LlmSummary));

        if (hasLlmSummaries)
        {
            sb.AppendLine("| Type | Kind | Project | Namespace | Implements | Inherits | Constructor Deps | Summary |");
            sb.AppendLine("|------|------|---------|-----------|------------|----------|-----------------|---------|");
        }
        else
        {
            sb.AppendLine("| Type | Kind | Project | Namespace | Implements | Inherits | Constructor Deps |");
            sb.AppendLine("|------|------|---------|-----------|------------|----------|-----------------|");
        }

        var ambiguous = GetAmbiguousShortNames(_graph.Nodes);

        var sorted = _graph.Nodes
            .OrderBy(n => n.Project)
            .ThenBy(n => n.Namespace)
            .ThenBy(n => n.ShortName);

        foreach (var node in sorted)
        {
            var implements = node.Implements.Count > 0
                ? string.Join(", ", node.Implements.Select(i => i.Split('.').Last()))
                : "—";
            var inherits = node.InheritsFrom.Count > 0
                ? string.Join(", ", node.InheritsFrom.Select(i => i.Split('.').Last()))
                : "—";
            var deps = node.ConstructorDependencies.Count > 0
                ? string.Join(", ", node.ConstructorDependencies.Select(d => d.Split('.').Last()))
                : "—";

            var display = DisplayName(node, ambiguous);
            if (hasLlmSummaries)
            {
                var summary = string.IsNullOrEmpty(node.LlmSummary) ? "—"
                    : node.LlmSummary.Split('.')[0] + ".";
                sb.AppendLine($"| {display} | {node.Kind} | {node.Project} | {node.Namespace} | {implements} | {inherits} | {deps} | {summary} |");
            }
            else
            {
                sb.AppendLine($"| {display} | {node.Kind} | {node.Project} | {node.Namespace} | {implements} | {inherits} | {deps} |");
            }
        }

        sb.AppendLine();
    }

    private void WriteSection8_AnomalyWarnings(StringBuilder sb)
    {
        var warnings = new List<string>();

        // Warn if project tree is derived (csproj parsing failed) but cross-project edges exist
        if (_graph.SurprisingEdges.Count > 0 && _graph.ProjectDependencies.Count > 0)
        {
            // Check if all deps came from edge derivation (no entry has zero-dep projects listed)
            // Simple heuristic: if every project in dep tree appears as a source in surprising edges
            var derivedProjects = _graph.SurprisingEdges.Select(e => e.Source.Project).Distinct().ToHashSet();
            var treeProjects = _graph.ProjectDependencies.Keys.ToHashSet();
            if (treeProjects.IsSubsetOf(derivedProjects))
                warnings.Add("Project dependency tree was inferred from type-level edges (no `.csproj` references found). Verify that project files contain `<ProjectReference>` elements.");
        }

        // Warn about duplicate short type names across different namespaces/projects
        var duplicateNames = _graph.Nodes
            .GroupBy(n => n.ShortName)
            .Where(g => g.Select(n => n.Namespace).Distinct().Count() > 1)
            .Select(g => g.Key)
            .OrderBy(n => n)
            .ToList();

        if (duplicateNames.Count > 0)
            warnings.Add($"**Duplicate short type names** across different namespaces ({duplicateNames.Count}): `{string.Join("`, `", duplicateNames.Take(10))}`{(duplicateNames.Count > 10 ? $" +{duplicateNames.Count - 10} more" : "")}. These are displayed with a namespace qualifier in this report.");

        // Warn about Unicode-confusable identifiers (non-ASCII chars in type names)
        var confusable = _graph.Nodes
            .Where(n => n.ShortName.Any(c => c > 127))
            .Select(n => n.ShortName)
            .Distinct()
            .ToList();

        if (confusable.Count > 0)
            warnings.Add($"**Unicode-confusable identifiers** detected: `{string.Join("`, `", confusable)}`. These may contain non-ASCII characters that look like ASCII (e.g. Cyrillic С vs Latin C) and can cause tooling/search issues.");

        if (warnings.Count == 0)
            return;

        sb.AppendLine("## ⚠ Anomaly Warnings");
        foreach (var w in warnings)
            sb.AppendLine($"- {w}");
        sb.AppendLine();
    }
}
