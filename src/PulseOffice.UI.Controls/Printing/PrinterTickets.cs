using System.Text.Json;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Printing;

public interface IPrinterTickets
{
    PrinterTicket For(string printerId);

    void Remember(string printerId, PrinterTicket ticket);
}

public sealed class JsonPrinterTickets(string path, ILogger<JsonPrinterTickets> logger) : IPrinterTickets
{
    private const int MostPrinters = 200;

    private sealed record Stored(PrintSides? Sides, Dictionary<string, string>? Values);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, ReadOnlyMemory<byte>> _native = new(StringComparer.Ordinal);
    private Dictionary<string, Stored>? _stored;

    public PrinterTicket For(string printerId)
    {
        ArgumentException.ThrowIfNullOrEmpty(printerId);
        lock (_gate)
        {
            var native = _native.GetValueOrDefault(printerId);
            return Load().GetValueOrDefault(printerId) is { } stored
                ? new PrinterTicket { Sides = stored.Sides, Values = stored.Values ?? [], Native = native }
                : new PrinterTicket { Native = native };
        }
    }

    public void Remember(string printerId, PrinterTicket ticket)
    {
        ArgumentException.ThrowIfNullOrEmpty(printerId);
        ArgumentNullException.ThrowIfNull(ticket);
        lock (_gate)
        {
            _native[printerId] = ticket.Native;
            var stored = Load();
            if (!stored.ContainsKey(printerId) && stored.Count >= MostPrinters) stored.Remove(stored.Keys.First());
            stored[printerId] = new Stored(ticket.Sides, ticket.Values.ToDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal));
            Save(stored);
        }
    }

    private Dictionary<string, Stored> Load()
    {
        if (_stored is not null) return _stored;
        try
        {
            if (File.Exists(path))
                _stored = (JsonSerializer.Deserialize<Dictionary<string, Stored?>>(File.ReadAllText(path)) ?? [])
                    .Where(entry => entry.Value is not null && (entry.Value.Sides is not { } sides || Enum.IsDefined(sides)))
                    .ToDictionary(entry => entry.Key, entry => entry.Value!, StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The remembered printer settings could not be read (PRN022): {Reason}", ex.Message);
        }

        return _stored ??= new Dictionary<string, Stored>(StringComparer.Ordinal);
    }

    private void Save(Dictionary<string, Stored> stored)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(stored));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The printer settings could not be remembered (PRN022): {Reason}", ex.Message);
        }
    }
}
