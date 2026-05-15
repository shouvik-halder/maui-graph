namespace MauiGraph.Graph.Models;

/// <summary>
/// Represents a type node in the solution graph.
/// </summary>
public record TypeNode
{
    /// <summary>
    /// Fully qualified name of the type.
    /// </summary>
    public required string FullyQualifiedName { get; init; }

    /// <summary>
    /// Short name of the type.
    /// </summary>
    public required string ShortName { get; init; }

    /// <summary>
    /// Project name containing the type.
    /// </summary>
    public required string Project { get; init; }

    /// <summary>
    /// Namespace of the type.
    /// </summary>
    public required string Namespace { get; init; }

    /// <summary>
    /// Kind of type (class, interface, record, enum, etc).
    /// </summary>
    public required NodeKind Kind { get; init; }

    /// <summary>
    /// File path where the type is defined.
    /// </summary>
    public required string FilePath { get; init; }

    /// <summary>
    /// List of interfaces implemented by this type.
    /// </summary>
    public List<string> Implements { get; init; } = [];

    /// <summary>
    /// Type that this type inherits from.
    /// </summary>
    public List<string> InheritsFrom { get; init; } = [];

    /// <summary>
    /// Constructor dependencies (parameter types).
    /// </summary>
    public List<string> ConstructorDependencies { get; init; } = [];

    /// <summary>
    /// XML documentation summary.
    /// </summary>
    public string? XmlDocSummary { get; set; }

    /// <summary>
    /// LLM-generated semantic summary.
    /// </summary>
    public string? LlmSummary { get; set; }

    /// <summary>
    /// Architectural role assigned by LLM.
    /// </summary>
    public string? ArchitecturalRole { get; set; }
}

/// <summary>
/// Kind of node in the graph.
/// </summary>
public enum NodeKind
{
    /// <summary>Class type.</summary>
    Class,

    /// <summary>Interface type.</summary>
    Interface,

    /// <summary>Record type.</summary>
    Record,

    /// <summary>Enum type.</summary>
    Enum,

    /// <summary>Delegate type.</summary>
    Delegate
}
