using Xunit;
using MauiGraph.Graph;
using MauiGraph.Graph.Models;

namespace MauiGraph.Tests;

/// <summary>
/// Tests for GraphBuilder graph construction logic.
/// </summary>
public class GraphBuilderTests
{
    [Fact]
    public void GraphBuilder_CreatesEdgesForImplementsAndDependencies()
    {
        // IFoo interface, FooImpl implements IFoo, BarService depends on IFoo
        var iFoo = new TypeNode { FullyQualifiedName = "Test.IFoo", ShortName = "IFoo", Project = "App", Namespace = "Test", Kind = NodeKind.Interface, FilePath = "IFoo.cs" };
        var fooImpl = new TypeNode { FullyQualifiedName = "Test.FooImpl", ShortName = "FooImpl", Project = "App", Namespace = "Test", Kind = NodeKind.Class, FilePath = "FooImpl.cs", Implements = ["Test.IFoo"] };
        var barService = new TypeNode { FullyQualifiedName = "Test.BarService", ShortName = "BarService", Project = "App", Namespace = "Test", Kind = NodeKind.Class, FilePath = "BarService.cs", ConstructorDependencies = ["Test.IFoo"] };

        var builder = new GraphBuilder();
        var graph = builder.Build([iFoo, fooImpl, barService], []);

        Assert.Equal(2, graph.Edges.Count);
        Assert.Contains(graph.Edges, e => e.Source == fooImpl && e.Target == iFoo && e.Kind == EdgeKind.Implements);
        Assert.Contains(graph.Edges, e => e.Source == barService && e.Target == iFoo && e.Kind == EdgeKind.DependsOn);
    }

    [Fact]
    public void GraphBuilder_IdentifiesGodNodes()
    {
        // Create a central node referenced by 6 others
        var hub = new TypeNode { FullyQualifiedName = "Test.IHub", ShortName = "IHub", Project = "App", Namespace = "Test", Kind = NodeKind.Interface, FilePath = "IHub.cs" };

        var dependents = Enumerable.Range(1, 6).Select(i => new TypeNode
        {
            FullyQualifiedName = $"Test.Service{i}",
            ShortName = $"Service{i}",
            Project = "App",
            Namespace = "Test",
            Kind = NodeKind.Class,
            FilePath = $"Service{i}.cs",
            ConstructorDependencies = ["Test.IHub"]
        }).ToList();

        var nodes = new List<TypeNode> { hub };
        nodes.AddRange(dependents);

        var builder = new GraphBuilder();
        var graph = builder.Build(nodes, []);

        Assert.Contains(hub, graph.GodNodes);
    }

    [Fact]
    public void GraphBuilder_IdentifiesSurprisingCrossProjectEdges()
    {
        var iGateway = new TypeNode { FullyQualifiedName = "Payments.IPaymentGateway", ShortName = "IPaymentGateway", Project = "Payments", Namespace = "Payments", Kind = NodeKind.Interface, FilePath = "IPaymentGateway.cs" };
        var checkoutService = new TypeNode { FullyQualifiedName = "App.CheckoutService", ShortName = "CheckoutService", Project = "App", Namespace = "App", Kind = NodeKind.Class, FilePath = "CheckoutService.cs", ConstructorDependencies = ["Payments.IPaymentGateway"] };

        var builder = new GraphBuilder();
        var graph = builder.Build([iGateway, checkoutService], []);

        Assert.Single(graph.SurprisingEdges);
        Assert.Equal("App", graph.SurprisingEdges[0].Source.Project);
        Assert.Equal("Payments", graph.SurprisingEdges[0].Target.Project);
    }

    [Fact]
    public void ClusterEngine_ClustersByNamespace()
    {
        var nodes = new List<TypeNode>
        {
            new() { FullyQualifiedName = "App.Services.AuthService", ShortName = "AuthService", Project = "App", Namespace = "App.Services", Kind = NodeKind.Class, FilePath = "" },
            new() { FullyQualifiedName = "App.Services.UserService", ShortName = "UserService", Project = "App", Namespace = "App.Services", Kind = NodeKind.Class, FilePath = "" },
            new() { FullyQualifiedName = "App.Models.User", ShortName = "User", Project = "App", Namespace = "App.Models", Kind = NodeKind.Class, FilePath = "" }
        };

        var engine = new ClusterEngine();
        var clusters = engine.ClusterByNamespace(nodes);

        Assert.Equal(2, clusters.Count);
        Assert.True(clusters.ContainsKey("Services"));
        Assert.True(clusters.ContainsKey("Models"));
    }

    [Fact]
    public void ClusterEngine_FallsBackToProjectWhenSingleNamespaceCluster()
    {
        var nodes = new List<TypeNode>
        {
            new() { FullyQualifiedName = "App.ServiceA", ShortName = "ServiceA", Project = "App", Namespace = "App", Kind = NodeKind.Class, FilePath = "" },
            new() { FullyQualifiedName = "App.ServiceB", ShortName = "ServiceB", Project = "App", Namespace = "App", Kind = NodeKind.Class, FilePath = "" }
        };

        var engine = new ClusterEngine();
        var clusters = engine.Cluster(nodes);

        // Should fall back to project clustering when only one namespace cluster
        Assert.Single(clusters);
        Assert.True(clusters.ContainsKey("App"));
    }

    [Fact]
    public void CopilotContextWriter_WritesInterfaceRegistry()
    {
        var iFoo = new TypeNode { FullyQualifiedName = "App.IFoo", ShortName = "IFoo", Project = "Core", Namespace = "App", Kind = NodeKind.Interface, FilePath = "IFoo.cs" };
        var fooImpl = new TypeNode { FullyQualifiedName = "App.FooImpl", ShortName = "FooImpl", Project = "Services", Namespace = "App", Kind = NodeKind.Class, FilePath = "FooImpl.cs", Implements = ["IFoo"] };

        var graph = new GraphBuilder().Build([iFoo, fooImpl], []);
        var writer = new MauiGraph.Reporting.CopilotContextWriter(graph);

        var outputPath = Path.Combine(Path.GetTempPath(), $"copilot-test-{Guid.NewGuid()}.md");
        writer.Write(outputPath);

        var content = File.ReadAllText(outputPath);
        Assert.Contains("IFoo", content);
        Assert.Contains("FooImpl", content);
        Assert.Contains("AUTO-GENERATED", content);
        Assert.True(content.Length < 24000);

        File.Delete(outputPath);
    }

    [Fact]
    public void CopilotContextWriter_ListsUnimplementedInterfaces()
    {
        var iOrphan = new TypeNode { FullyQualifiedName = "App.IOrphan", ShortName = "IOrphan", Project = "Core", Namespace = "App", Kind = NodeKind.Interface, FilePath = "IOrphan.cs" };

        var graph = new GraphBuilder().Build([iOrphan], []);
        var writer = new MauiGraph.Reporting.CopilotContextWriter(graph);

        var outputPath = Path.Combine(Path.GetTempPath(), $"copilot-test-{Guid.NewGuid()}.md");
        writer.Write(outputPath);

        var content = File.ReadAllText(outputPath);
        Assert.Contains("IOrphan", content);
        Assert.Contains("no implementations found", content);

        File.Delete(outputPath);
    }

    [Fact]
    public void CopilotContextWriter_WritesDependencyMap()
    {
        var iAuth = new TypeNode { FullyQualifiedName = "Core.IAuth", ShortName = "IAuth", Project = "Core", Namespace = "Core", Kind = NodeKind.Interface, FilePath = "IAuth.cs" };
        var loginVm = new TypeNode { FullyQualifiedName = "App.LoginViewModel", ShortName = "LoginViewModel", Project = "App", Namespace = "App", Kind = NodeKind.Class, FilePath = "LoginViewModel.cs", ConstructorDependencies = ["IAuth"] };

        var graph = new GraphBuilder().Build([iAuth, loginVm], []);
        var writer = new MauiGraph.Reporting.CopilotContextWriter(graph);

        var outputPath = Path.Combine(Path.GetTempPath(), $"copilot-test-{Guid.NewGuid()}.md");
        writer.Write(outputPath);

        var content = File.ReadAllText(outputPath);
        Assert.Contains("LoginViewModel", content);
        Assert.Contains("IAuth", content);

        File.Delete(outputPath);
    }
}
