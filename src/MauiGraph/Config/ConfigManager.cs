using System.Text.Json;
using System.Text.Json.Serialization;
using Spectre.Console;

namespace MauiGraph.Config;

/// <summary>
/// Configuration model for MauiGraph.
/// </summary>
public class MauiGraphConfig
{
    /// <summary>
    /// Anthropic API key for LLM enrichment.
    /// </summary>
    [JsonPropertyName("anthropicApiKey")]
    public string? AnthropicApiKey { get; set; }

    /// <summary>
    /// Model to use for LLM enrichment.
    /// </summary>
    [JsonPropertyName("model")]
    public string Model { get; set; } = "claude-sonnet-4-20250514";

    /// <summary>
    /// Whether to skip LLM enrichment.
    /// </summary>
    [JsonPropertyName("skipLlm")]
    public bool SkipLlm { get; set; } = false;

    /// <summary>
    /// Output folder for reports and config.
    /// </summary>
    [JsonPropertyName("outputFolder")]
    public string OutputFolder { get; set; } = ".mauigraph";
}

/// <summary>
/// Manages MauiGraph configuration.
/// </summary>
public class ConfigManager
{
    private const string ConfigFileName = "config.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Loads or creates the MauiGraph configuration.
    /// </summary>
    /// <param name="root">The root directory to load configuration from.</param>
    /// <returns>The loaded or created MauiGraphConfig.</returns>
    public static MauiGraphConfig Load(DirectoryInfo root)
    {
        var mauigraphDir = Path.Combine(root.FullName, ".mauigraph");
        var configPath = Path.Combine(mauigraphDir, ConfigFileName);

        if (File.Exists(configPath))
        {
            try
            {
                var json = File.ReadAllText(configPath);
                var config = JsonSerializer.Deserialize<MauiGraphConfig>(json, JsonOptions);
                return config ?? new MauiGraphConfig();
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[bold red]Error:[/] Failed to parse config.json: {ex.Message}");
                return new MauiGraphConfig();
            }
        }

        // Create default config
        var defaultConfig = new MauiGraphConfig();
        
        try
        {
            Directory.CreateDirectory(mauigraphDir);
            var json = JsonSerializer.Serialize(defaultConfig, JsonOptions);
            File.WriteAllText(configPath, json);
            
            AnsiConsole.MarkupLine($"[bold yellow]⊘[/] Created .mauigraph/config.json");
            AnsiConsole.MarkupLine("[yellow]Add your [bold]AnthropicApiKey[/] to enable LLM enrichment.[/]");
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[yellow]Warning: Could not create config file: {ex.Message}[/]");
        }

        return defaultConfig;
    }
}

