using System.ComponentModel;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public interface ICupsOptionReader
{
    PrinterDescription Read(string listing);
}

public sealed class CupsOptionReader : ICupsOptionReader
{
    private static readonly string[] ManagedByTheApp = ["PageSize", "PageRegion", "Collate"];
    private static readonly string[] DuplexKeys = ["Duplex", "JCLDuplex", "EFDuplex", "EFDuplexing", "KD03Duplex", "ARDuplex"];

    private static readonly (PrinterFeature Feature, string[] Keys)[] FeatureKeys =
    [
        (PrinterFeature.Color, ["ColorModel", "ColorMode", "HPColorMode", "SelectColor", "ARCMode", "BRMonoColor", "CNColorMode", "KMColorMode", "OKControl", "print-color-mode"]),
        (PrinterFeature.Tray, ["InputSlot", "HPPaperSource", "media-source"]),
        (PrinterFeature.Quality, ["cupsPrintQuality", "print-quality", "StpQuality", "OutputMode", "HPPrintQuality", "PrintQuality", "Quality", "Resolution"]),
    ];

    public PrinterDescription Read(string listing)
    {
        ArgumentNullException.ThrowIfNull(listing);
        PrintSides? sides = null;
        var options = new List<PrinterOption>();
        foreach (var line in listing.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Option(line) is not { } option || ManagedByTheApp.Contains(option.Key, StringComparer.OrdinalIgnoreCase)) continue;
            if (sides is null && DuplexKeys.Contains(option.Key, StringComparer.OrdinalIgnoreCase) && option.Choices.Any(choice => Sides(choice.Id) is PrintSides.LongEdge or PrintSides.ShortEdge))
                sides = Sides(option.Current) ?? PrintSides.OneSided;
            else if (option.Choices.Count > 1) options.Add(option);
        }

        foreach (var (feature, keys) in FeatureKeys)
        {
            var position = keys.Select(key => options.FindIndex(option => string.Equals(option.Key, key, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(index => index >= 0, -1);
            if (position >= 0) options[position] = options[position] with { Feature = feature };
        }

        return new PrinterDescription(sides, options);
    }

    private PrinterOption? Option(string line)
    {
        var separator = line.IndexOf(": ", StringComparison.Ordinal);
        if (separator <= 0) return null;
        var heading = line[..separator];
        var slash = heading.IndexOf('/', StringComparison.Ordinal);
        var key = slash < 0 ? heading : heading[..slash];
        if (key.Length == 0 || key.Contains(' ', StringComparison.Ordinal)) return null;
        var listed = line[(separator + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = listed.FirstOrDefault(choice => choice.Length > 1 && choice[0] == '*')?[1..];
        var choices = listed.Select(choice => choice.TrimStart('*'))
            .Where(choice => choice.Length > 0 && !choice.StartsWith("Custom.", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Select(choice => new PrinterOptionChoice(choice, choice))
            .ToList();
        if (choices.Count == 0) return null;
        var name = slash < 0 || slash == heading.Length - 1 ? key : heading[(slash + 1)..];
        return new PrinterOption(key, name, PrinterFeature.Other, choices, choices.Any(choice => choice.Id == current) ? current! : choices[0].Id);
    }

    private PrintSides? Sides(string choice) => choice.ToUpperInvariant() switch
    {
        "NONE" or "FALSE" or "OFF" or "SIMPLEX" => PrintSides.OneSided,
        "DUPLEXNOTUMBLE" or "LONGEDGE" or "TOP" => PrintSides.LongEdge,
        "DUPLEXTUMBLE" or "SHORTEDGE" or "BOTTOM" => PrintSides.ShortEdge,
        _ => null,
    };
}

public sealed class CupsPrinterSettings(IExternalProcess processes, ICupsOptionReader reader, ILogger<CupsPrinterSettings> logger) : IPrinterSettings
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    public bool HasNativeDialog => false;

    public async Task<OperationResult<PrinterDescription>> DescribeAsync(string printerId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(printerId);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Patience);
        try
        {
            var outcome = await processes.RunAsync("lpoptions", ["-p", printerId, "-l"],
                new Dictionary<string, string> { ["LC_ALL"] = "C", ["LANG"] = "C" }, ct: limit.Token).ConfigureAwait(false);
            if (outcome is null) return Failure("PRN018", printerId, "lpoptions could not be started");
            if (!outcome.Succeeded) return Failure("PRN018", printerId, outcome.Explanation("lpoptions"));
            if (outcome.Output.Length == 0 && outcome.Error.Trim() is { Length: > 0 } silent)
                logger.LogInformation("Printer {Printer} reports no options: {Reason}", printerId, silent);
            return OperationResult<PrinterDescription>.Ok(reader.Read(outcome.Output));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Failure("PRN019", printerId, $"no answer within {Patience.TotalSeconds:0} seconds");
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            return Failure("PRN018", printerId, ex.Message);
        }
    }

    public Task<OperationResult<PrinterTicket?>> EditAsync(string printerId, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default) =>
        Task.FromResult(OperationResult<PrinterTicket?>.Ok(null));

    private OperationResult<PrinterDescription> Failure(string code, string printer, string reason)
    {
        logger.LogWarning("The settings of printer {Printer} could not be read ({Code}): {Reason}", printer, code, reason);
        return OperationResult<PrinterDescription>.Fail(Diagnostic.Error(code, reason).With(printer, reason));
    }
}
