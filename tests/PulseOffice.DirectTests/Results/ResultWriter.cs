using System.Text.Json;

namespace PulseOffice.DirectTests.Results;

public interface IResultWriter
{
    string Write(DocumentResult result);
}

public sealed class JsonResultWriter(DirectTestSettings settings) : IResultWriter
{
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public string Write(DocumentResult result)
    {
        var folder = Path.Combine(settings.RunFolder, "results");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, result.File.Replace("/", "__", StringComparison.Ordinal) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(result, _options));
        return path;
    }
}
