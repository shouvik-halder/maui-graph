using Spectre.Console;
using MauiGraph.Analysis;
using MauiGraph.Config;
using MauiGraph.Graph;
using MauiGraph.Graph.Models;
using MauiGraph.Reporting;

namespace MauiGraph.Commands;

/// <summary>
/// Main command handler that orchestrates the analysis workflow.
/// </summary>
public class RunCommand
{
    private readonly DirectoryInfo _root;
    private readonly bool _skipLlm;

    /// <summary>
    /// Initializes a new instance of the RunCommand class.
    /// </summary>
    public RunCommand(DirectoryInfo root, bool skipLlm)
    {
        _root = root;
        _skipLlm = skipLlm;
    }

    /// <summary>
    /// Executes the analysis workflow asynchronously.
    /// </summary>
    public async Task ExecuteAsync()
    {
        MauiGraphConfig config = null!;
        string solutionPath = null!;
        List<TypeNode> types = null!;
        SolutionGraph solutionGraph = null!;

        await AnsiConsole.Progress()
            .Columns(new ProgressColumn[]
            {
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new PercentageColumn(),
                new SpinnerColumn()
            })
            .StartAsync(async ctx =>
            {
                var task1 = ctx.AddTask("[green]Loading configuration[/]");
                config = ConfigManager.Load(_root);
                task1.Increment(100);

                var task2 = ctx.AddTask("[green]Finding solution[/]");
                solutionPath = SolutionLoader.FindSolution(_root);
                task2.Increment(100);

                var task3 = ctx.AddTask("[green]Extracting types[/]");
                var extractor = new RoslynExtractor();
                types = await extractor.ExtractAsync(solutionPath);
                task3.Increment(100);

                var task4 = ctx.AddTask("[green]Building graph[/]");
                var projectDeps = new ProjectReferenceParser().ParseProjectReferences(solutionPath);
                var allProjectNames = GetProjectNamesFromSln(solutionPath);
                var builder = new GraphBuilder();
                solutionGraph = builder.Build(types, projectDeps, allProjectNames);
                var clusterEngine = new ClusterEngine();
                var clusters = clusterEngine.Cluster(types);
                solutionGraph.Clusters.Clear();
                foreach (var (k, v) in clusters) solutionGraph.Clusters[k] = v;
                task4.Increment(100);

                var task5 = ctx.AddTask("[green]Generating report[/]");
                var outputFolder = Path.Combine(_root.FullName, config.OutputFolder);
                var outputPath = Path.Combine(outputFolder, "GRAPH_REPORT.md");
                var reporter = new MarkdownReporter(solutionGraph, config, _skipLlm);
                reporter.Write(outputPath);
                task5.Increment(100);

                var task6 = ctx.AddTask("[green]Writing Copilot context[/]");
                var githubDir = Path.Combine(_root.FullName, ".github");
                var copilotPath = Path.Combine(githubDir, "copilot-instructions.md");
                Directory.CreateDirectory(githubDir);
                var contextWriter = new CopilotContextWriter(solutionGraph);
                contextWriter.Write(copilotPath);
                task6.Increment(100);

                await Task.CompletedTask;
            });

        AnsiConsole.MarkupLine($"[green]Solution:[/] {solutionPath}");
        AnsiConsole.WriteLine();

        if (!_skipLlm && string.IsNullOrWhiteSpace(config.AnthropicApiKey))
            AnsiConsole.MarkupLine("[yellow]LLM Mode:[/] Static (no API key configured)");
        else if (!_skipLlm && !string.IsNullOrWhiteSpace(config.AnthropicApiKey))
            AnsiConsole.MarkupLine("[green]LLM Mode:[/] Enabled");
        else
            AnsiConsole.MarkupLine("[yellow]LLM Mode:[/] Skipped");

        AnsiConsole.WriteLine();

        // Type table
        if (types.Count > 0)
        {
            var table = new Table();
            table.AddColumn("[bold]Project[/]");
            table.AddColumn("[bold]Kind[/]");
            table.AddColumn("[bold]Short Name[/]");
            table.AddColumn("[bold]Implements[/]");
            table.AddColumn("[bold]Constructor Deps[/]");

            foreach (var type in types.OrderBy(t => t.Project).ThenBy(t => t.Kind).ThenBy(t => t.ShortName))
            {
                table.AddRow(
                    type.Project,
                    type.Kind.ToString(),
                    type.ShortName,
                    type.Implements.Count > 0 ? string.Join(", ", type.Implements.Select(i => i.Split('.').Last())) : "—",
                    type.ConstructorDependencies.Count > 0 ? string.Join(", ", type.ConstructorDependencies.Select(d => d.Split('.').Last())) : "—");
            }

            AnsiConsole.Write(table);
            AnsiConsole.WriteLine();
        }

        // God nodes
        if (solutionGraph.GodNodes.Count > 0)
        {
            AnsiConsole.MarkupLine("[bold yellow]God Nodes (most connected types):[/]");
            foreach (var node in solutionGraph.GodNodes.Take(10))
            {
                var degree = GraphBuilder.GetDegree(solutionGraph, node);
                AnsiConsole.MarkupLine($"  [yellow]{node.ShortName}[/] ({node.Kind}, {node.Project}) — {degree} connections");
            }
            AnsiConsole.WriteLine();
        }

        // Surprising edges
        if (solutionGraph.SurprisingEdges.Count > 0)
        {
            AnsiConsole.MarkupLine($"[bold magenta]Surprising cross-project edges:[/] {solutionGraph.SurprisingEdges.Count}");
            foreach (var edge in solutionGraph.SurprisingEdges)
            {
                AnsiConsole.MarkupLine($"  [magenta]{edge.Source.ShortName}[/] ({edge.Source.Project}) → [magenta]{edge.Target.ShortName}[/] ({edge.Target.Project})");
            }
            AnsiConsole.WriteLine();
        }

        // Summary
        AnsiConsole.MarkupLine(
            $"[bold]Summary:[/] {types.Count} types · {solutionGraph.Edges.Count} edges · " +
            $"{solutionGraph.Clusters.Count} clusters · {solutionGraph.GodNodes.Count} god nodes");

        var reportPath = Path.Combine(_root.FullName, config.OutputFolder, "GRAPH_REPORT.md");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[bold green]✓ Report written to[/] [blue]{reportPath}[/]");
        AnsiConsole.MarkupLine($"[bold green]✓ Copilot context written to[/] [blue].github/copilot-instructions.md[/]");
    }

    /// <summary>
    /// Reads the authoritative project name list directly from the .sln file.
    /// </summary>
    private static List<string> GetProjectNamesFromSln(string solutionPath)
    {
        var names = new List<string>();
        try
        {
            foreach (var line in File.ReadAllLines(solutionPath))
            {
                if (!line.TrimStart().StartsWith("Project(")) continue;
                var match = System.Text.RegularExpressions.Regex.Match(
                    line,
                    @"Project\(""[^""]+""\)\s*=\s*""([^""]+)"",\s*""([^""]+)""");
                if (!match.Success) continue;
                var relativePath = match.Groups[2].Value.Trim();
                if (relativePath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                    names.Add(match.Groups[1].Value.Trim());
            }
        }
        catch { /* non-fatal */ }
        return names;
    }
}


