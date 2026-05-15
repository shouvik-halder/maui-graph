using MauiGraph.Graph.Models;

namespace MauiGraph.Graph;

/// <summary>
/// Represents the complete knowledge graph for a solution.
/// </summary>
public class SolutionGraph
{
    /// <summary>
    /// Authoritative list of all project names read from the .sln file.
    /// Use this for project counts and enumeration, not TypeNode.Project values.
    /// </summary>
    public List<string> Projects { get; init; } = [];

    /// <summary>All type nodes in the graph.</summary>
    public List<TypeNode> Nodes { get; init; } = [];

    /// <summary>All relationship edges in the graph.</summary>
    public List<RelationshipEdge> Edges { get; init; } = [];

    /// <summary>Clusters of related nodes (by namespace or project).</summary>
    public Dictionary<string, List<TypeNode>> Clusters { get; set; } = [];

    /// <summary>Highly-connected nodes (degree >= 5).</summary>
    public List<TypeNode> GodNodes { get; init; } = [];

    /// <summary>Cross-project constructor dependency edges.</summary>
    public List<RelationshipEdge> SurprisingEdges { get; init; } = [];

    /// <summary>Project-to-referenced-projects mapping.</summary>
    public Dictionary<string, List<string>> ProjectDependencies { get; init; } = [];
}
