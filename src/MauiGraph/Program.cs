using System.CommandLine;
using Microsoft.Build.Locator;
using MauiGraph.Commands;
using Spectre.Console;

MSBuildLocator.RegisterDefaults();

var rootCommand = new RootCommand("MauiGraph - Analyze your .NET MAUI solution and generate a knowledge graph.");

var pathOption = new Option<DirectoryInfo?>(
    ["--path", "-p"],
    () => new DirectoryInfo(Directory.GetCurrentDirectory()),
    "Path to the MAUI solution directory");

var skipLlmOption = new Option<bool>(
    ["--skip-llm"],
    () => false,
    "Skip LLM enrichment and generate static report only");

rootCommand.AddOption(pathOption);
rootCommand.AddOption(skipLlmOption);

rootCommand.SetHandler(async (path, skipLlm) =>
{
    try
    {
        var runCommand = new RunCommand(path!, skipLlm);
        await runCommand.ExecuteAsync();
    }
    catch (FileNotFoundException ex)
    {
        AnsiConsole.MarkupLine($"[bold red]Error:[/] {ex.Message}");
        Environment.Exit(1);
    }
    catch (InvalidOperationException ex)
    {
        AnsiConsole.MarkupLine($"[bold red]Error:[/] {ex.Message}");
        Environment.Exit(1);
    }
    catch (Exception ex)
    {
        AnsiConsole.MarkupLine($"[bold red]Unexpected error:[/] {ex.Message}");
        AnsiConsole.WriteException(ex);
        Environment.Exit(1);
    }
}, pathOption, skipLlmOption);

return await rootCommand.InvokeAsync(args);
