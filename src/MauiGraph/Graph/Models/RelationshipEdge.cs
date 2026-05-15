namespace MauiGraph.Graph.Models;

/// <summary>
/// Represents a relationship between two type nodes.
/// </summary>
public record RelationshipEdge(TypeNode Source, TypeNode Target, EdgeKind Kind);

/// <summary>
/// Kind of relationship edge.
/// </summary>
public enum EdgeKind
{
    /// <summary>Source implements Target interface.</summary>
    Implements,

    /// <summary>Source inherits from Target.</summary>
    Inherits,

    /// <summary>Source depends on Target (constructor injection).</summary>
    DependsOn,

    /// <summary>Source project references Target project.</summary>
    ProjectReferences
}
