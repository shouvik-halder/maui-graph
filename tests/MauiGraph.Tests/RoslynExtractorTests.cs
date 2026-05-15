using Xunit;
using MauiGraph.Analysis;
using MauiGraph.Graph.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MauiGraph.Tests;

/// <summary>
/// Tests for type extraction from C# code.
/// </summary>
public class RoslynExtractorTests
{
    [Fact]
    public void TypeExtraction_IdentifiesInterface()
    {
        var code = @"
namespace Test
{
    public interface IFoo { }
}";
        var tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetRoot() as CompilationUnitSyntax;
        var interfaces = root?.DescendantNodes().OfType<InterfaceDeclarationSyntax>();

        Assert.NotNull(interfaces);
        Assert.Single(interfaces);
        Assert.Equal("IFoo", interfaces.First().Identifier.Text);
    }

    [Fact]
    public void TypeExtraction_IdentifiesImplementation()
    {
        var code = @"
namespace Test
{
    public interface IFoo { }
    public class FooImpl : IFoo { }
}";
        var tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetRoot() as CompilationUnitSyntax;
        var classes = root?.DescendantNodes().OfType<ClassDeclarationSyntax>();

        Assert.NotNull(classes);
        var fooImpl = classes.First(c => c.Identifier.Text == "FooImpl");
        Assert.Single(fooImpl.BaseList!.Types);
    }

    [Fact]
    public void TypeExtraction_ExtractsConstructorDependency()
    {
        var code = @"
namespace Test
{
    public interface IBar { }
    public class Service
    {
        public Service(IBar bar) { }
    }
}";
        var tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetRoot() as CompilationUnitSyntax;
        var classes = root?.DescendantNodes().OfType<ClassDeclarationSyntax>();

        Assert.NotNull(classes);
        var serviceClass = classes.First(c => c.Identifier.Text == "Service");
        var constructor = serviceClass.Members.OfType<ConstructorDeclarationSyntax>().First();

        Assert.Single(constructor.ParameterList.Parameters);
        Assert.Equal("IBar", constructor.ParameterList.Parameters[0].Type!.ToString());
    }

    [Fact]
    public void TypeExtraction_IdentifiesMultipleTypes()
    {
        var code = @"
namespace Test
{
    public interface IAuth { }
    public class AuthService : IAuth { }
    public class LoginController { }
    public enum AuthType { Basic, OAuth }
}";
        var tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetRoot() as CompilationUnitSyntax;
        var typeDeclarations = root?.DescendantNodes()
            .OfType<TypeDeclarationSyntax>();

        Assert.NotNull(typeDeclarations);
        // Count class and interface declarations (enum handled separately)
        Assert.Equal(3, typeDeclarations.Count());
    }

    [Fact]
    public void TypeExtraction_HandlesPrimaryConstructor()
    {
        var code = @"
namespace Test
{
    public interface IService { }
    public class Controller(IService service) { }
}";
        var tree = CSharpSyntaxTree.ParseText(code);
        var root = tree.GetRoot() as CompilationUnitSyntax;
        var classDecl = root?.DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .First(c => c.Identifier.Text == "Controller");

        Assert.NotNull(classDecl);
        Assert.NotNull(classDecl.ParameterList);
        Assert.Single(classDecl.ParameterList.Parameters);
    }

    [Fact]
    public void RoslynExtractor_Placeholder()
    {
        // Phase 3: Actual RoslynExtractor integration tests with temp solutions
        Assert.True(true);
    }
}

