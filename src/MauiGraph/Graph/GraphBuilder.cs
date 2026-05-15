using MauiGraph.Graph.Models;
using QuikGraph;

namespace MauiGraph.Graph;

/// <summary>
/// Builds a SolutionGraph from extracted type nodes and project dependencies.
/// </summary>
public class GraphBuilder
{
    /// <summary>
    /// Builds the complete solution graph from type nodes and project references.
    /// </summary>
    /// <param name="nodes">Extracted type nodes.</param>
    /// <param name="projectDeps">Project-to-project dependency map.</param>
    /// <param name="projectNames">Optional authoritative project names from solution file.</param>
    /// <returns>A populated SolutionGraph.</returns>
    public SolutionGraph Build(List<TypeNode> nodes, Dictionary<string, List<string>> projectDeps, List<string>? projectNames = null)
    {
        var graph = new BidirectionalGraph<TypeNode, TaggedEdge<TypeNode, string>>();
        var edges = new List<RelationshipEdge>();

        // Build FQN lookup and short-name lookup (for when extractor stores unqualified names)
        var fqnLookup = nodes
            .GroupBy(n => n.FullyQualifiedName)
            .ToDictionary(g => g.Key, g => g.First());

        var shortNameLookup = nodes
            .GroupBy(n => n.ShortName)
            .ToDictionary(g => g.Key, g => g.First());

        TypeNode? Resolve(string name) =>
            fqnLookup.TryGetValue(name, out var byFqn) ? byFqn :
            shortNameLookup.TryGetValue(name, out var byShort) ? byShort : null;

        // Add all vertices
        foreach (var node in nodes)
            graph.AddVertex(node);

        // Add edges
        foreach (var node in nodes)
        {
            foreach (var name in node.Implements)
            {
                var target = Resolve(name);
                if (target != null && target != node)
                {
                    graph.AddEdge(new TaggedEdge<TypeNode, string>(node, target, "IMPLEMENTS"));
                    edges.Add(new RelationshipEdge(node, target, EdgeKind.Implements));
                }
            }

            foreach (var name in node.InheritsFrom)
            {
                var target = Resolve(name);
                if (target != null && target != node)
                {
                    graph.AddEdge(new TaggedEdge<TypeNode, string>(node, target, "INHERITS"));
                    edges.Add(new RelationshipEdge(node, target, EdgeKind.Inherits));
                }
            }

            foreach (var name in node.ConstructorDependencies)
            {
                var target = Resolve(name);
                if (target != null && target != node)
                {
                    graph.AddEdge(new TaggedEdge<TypeNode, string>(node, target, "DEPENDS_ON"));
                    edges.Add(new RelationshipEdge(node, target, EdgeKind.DependsOn));
                }
            }
        }

        // Find god nodes (degree >= 5)
        var godNodes = nodes
            .Where(n =>
            {
                var inDeg = graph.ContainsVertex(n) ? graph.InDegree(n) : 0;
                var outDeg = graph.ContainsVertex(n) ? graph.OutDegree(n) : 0;
                return inDeg + outDeg >= 5;
            })
            .OrderByDescending(n => graph.InDegree(n) + graph.OutDegree(n))
            .ToList();

        // Find surprising edges (cross-project DependsOn)
        var surprisingEdges = edges
            .Where(e => e.Kind == EdgeKind.DependsOn && e.Source.Project != e.Target.Project)
            .ToList();

        // Derive project dependency tree from type-level edges when .csproj parsing found none
        var effectiveProjectDeps = projectDeps.Count > 0
            ? projectDeps
            : DeriveProjectDependencies(edges);

        return new SolutionGraph
        {
            Projects = projectNames ?? nodes.Select(n => n.Project).Distinct().OrderBy(p => p).ToList(),
            Nodes = nodes,
            Edges = edges,
            GodNodes = godNodes,
            SurprisingEdges = surprisingEdges,
            ProjectDependencies = effectiveProjectDeps
        };
    }

    /// <summary>
    /// Returns the degree (in + out) of a node in the graph.
    /// </summary>
    internal static int GetDegree(SolutionGraph graph, TypeNode node)
    {
        return graph.Edges.Count(e => e.Source == node || e.Target == node);
    }

    private static Dictionary<string, List<string>> DeriveProjectDependencies(List<RelationshipEdge> edges)
    {
        var result = new Dictionary<string, List<string>>();

        foreach (var edge in edges.Where(e => e.Source.Project != e.Target.Project))
        {
            if (!result.TryGetValue(edge.Source.Project, out var deps))
            {
                deps = [];
                result[edge.Source.Project] = deps;
            }
            if (!deps.Contains(edge.Target.Project))
                deps.Add(edge.Target.Project);
        }

        return result;
    }
}
