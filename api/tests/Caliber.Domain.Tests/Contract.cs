using System.Text.Json;

namespace Caliber.Domain.Tests;

/// <summary>Opens the real files in the folder contracts, which all services share.</summary>
internal static class Contract
{
    /// <summary>Walks up from the test binaries to the repository and opens the schema.</summary>
    /// <param name="name">Name and version, for example <c>execution-job.v1</c>.</param>
    public static JsonElement Load(string name)
    {
        string file = $"contracts/schemas/{name}.schema.json";
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, file)))
        {
            folder = folder.Parent;
        }

        string path = Path.Combine(folder?.FullName ?? throw new FileNotFoundException(file), file);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }
}
