using MauiGraph.Graph.Models;

namespace MauiGraph.Graph;

/// <summary>
/// Clusters type nodes by namespace or project.
/// </summary>
public class ClusterEngine
{
    /// <summary>
    /// Clusters nodes by their top-level namespace segment (after the solution name).
    /// </summary>
    /// <param name="nodes">Type nodes to cluster.</param>
    /// <returns>Dictionary of cluster name to list of nodes.</returns>
    public Dictionary<string, List<TypeNode>> ClusterByNamespace(List<TypeNode> nodes)
    {
        var clusters = new Dictionary<string, List<TypeNode>>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in nodes)
        {
            var key = GetNamespaceClusterKey(node.Namespace, node.Project);
            if (!clusters.TryGetValue(key, out var list))
            {
                list = [];
                clusters[key] = list;
            }
            list.Add(node);
        }

        return clusters;
    }

    /// <summary>
    /// Clusters nodes by project.
    /// </summary>
    /// <param name="nodes">Type nodes to cluster.</param>
    /// <returns>Dictionary of project name to list of nodes.</returns>
    public Dictionary<string, List<TypeNode>> ClusterByProject(List<TypeNode> nodes)
    {
        return nodes
            .GroupBy(n => n.Project)
            .ToDictionary(g => g.Key, g => g.ToList());
    }

    /// <summary>
    /// Selects the best clustering strategy: namespace if multiple clusters exist, otherwise project.
    /// </summary>
    /// <param name="nodes">Type nodes to cluster.</param>
    /// <returns>The best clustering of nodes.</returns>
    public Dictionary<string, List<TypeNode>> Cluster(List<TypeNode> nodes)
    {
        var byNamespace = ClusterByNamespace(nodes);

        // Fall back to project clustering if namespace produces only one cluster
        if (byNamespace.Count <= 1)
            return ClusterByProject(nodes);

        return byNamespace;
    }

    private string GetNamespaceClusterKey(string ns, string projectFallback)
    {
        if (string.IsNullOrWhiteSpace(ns))
            return projectFallback;

        var parts = ns.Split('.');
        if (parts.Length == 1)
            return parts[0];

        // Use second segment if first looks like a root name (e.g. "MauiGraph.Services" -> "Services")
        // Skip the first segment if it matches any project prefix
        return parts.Length >= 2 ? parts[1] : parts[0];
    }
}
