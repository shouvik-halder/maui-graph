namespace MauiGraph.Analysis;

/// <summary>
/// Detects and loads .NET solution files.
/// </summary>
public class SolutionLoader
{
    /// <summary>
    /// Finds a .sln file in the specified directory.
    /// </summary>
    /// <param name="root">The directory to search in.</param>
    /// <returns>The full path to the found .sln file.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no .sln file is found.</exception>
    /// <exception cref="InvalidOperationException">Thrown when multiple .sln files are found.</exception>
    public static string FindSolution(DirectoryInfo root)
    {
        var slnFiles = Directory.GetFiles(root.FullName, "*.sln", SearchOption.TopDirectoryOnly);

        if (slnFiles.Length == 0)
        {
            throw new FileNotFoundException(
                $"No .sln file found in {root.FullName}. Run mauigraph from your solution root.");
        }

        if (slnFiles.Length > 1)
        {
            var paths = string.Join("\n  ", slnFiles);
            throw new InvalidOperationException(
                $"Found multiple .sln files in {root.FullName}:\n  {paths}\n" +
                "Please use --path to specify which solution to analyze.");
        }

        return slnFiles[0];
    }
}
