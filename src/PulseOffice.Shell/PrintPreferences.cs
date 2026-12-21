using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Shell;

public interface IPrintPreferences
{
    string? PrinterId { get; }

    int Copies { get; }

    bool Collate { get; }

    void Save(string? printerId, int copies, bool collate);
}

public sealed class JsonPrintPreferences(string path, ILogger<JsonPrintPreferences> logger) : IPrintPreferences
{
    private const int MostCopies = 999;

    private sealed record Stored(string? Printer, int Copies = 1, bool Collate = true);

    private readonly Lazy<Stored?> _read = new(() => Read(path, logger));
    private Stored? _saved;

    public string? PrinterId => Current.Printer;

    public int Copies => Math.Clamp(Current.Copies, 1, MostCopies);

    public bool Collate => Current.Collate;

    private Stored Current => _saved ?? _read.Value ?? new Stored(null);

    public void Save(string? printerId, int copies, bool collate)
    {
        _saved = new Stored(printerId, copies, collate);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_saved));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The print defaults could not be saved: {Reason}", ex.Message);
        }
    }

    private static Stored? Read(string path, ILogger logger)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Stored>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The print defaults could not be read: {Reason}", ex.Message);
            return null;
        }
    }
}
