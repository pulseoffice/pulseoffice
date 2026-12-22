using System.Globalization;
using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public sealed record PrinterBin(short Id, string Name);

public sealed record PrinterResolution(int Horizontal, int Vertical);

public sealed record PrinterDeviceFacts(bool Duplex, bool Color, IReadOnlyList<PrinterBin> Bins, IReadOnlyList<PrinterResolution> Resolutions);

public interface IPrinterDriver
{
    bool IsAvailable { get; }

    OperationResult<DeviceMode> Mode(string printer);

    PrinterDeviceFacts Facts(string printer);

    OperationResult<DeviceMode> Merge(string printer, DeviceMode mode);

    Task<OperationResult<DeviceMode?>> EditAsync(string printer, DeviceMode mode, IntPtr owner);
}

public interface IDeviceModeTicket
{
    PrinterDescription Describe(DeviceMode mode, PrinterDeviceFacts facts);

    PrinterTicket Read(DeviceMode mode, PrinterDeviceFacts facts);

    DeviceMode Apply(DeviceMode standard, PrinterTicket ticket);
}

public sealed class DeviceModeTicket : IDeviceModeTicket
{
    private const string ColorKey = "color";
    private const string TrayKey = "tray";
    private const string QualityKey = "quality";
    private const string Colored = "color";
    private const string Monochrome = "monochrome";
    private const short MonochromeValue = 1;
    private const short ColorValue = 2;
    private const short Simplex = 1;
    private const short DuplexVertical = 2;
    private const short DuplexHorizontal = 3;

    private static readonly (short Value, string Id)[] NamedQualities = [(-1, "draft"), (-2, "low"), (-3, "medium"), (-4, "high")];

    public PrinterDescription Describe(DeviceMode mode, PrinterDeviceFacts facts)
    {
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(facts);
        var options = new List<PrinterOption>();
        if (facts.Color)
            options.Add(new PrinterOption(ColorKey, "Color", PrinterFeature.Color,
                [new PrinterOptionChoice(Colored, "Color"), new PrinterOptionChoice(Monochrome, "Black and white")],
                mode.Color == MonochromeValue ? Monochrome : Colored));

        Add(options, TrayKey, "Paper source", PrinterFeature.Tray,
            [.. facts.Bins.DistinctBy(bin => bin.Id).Select(bin => new PrinterOptionChoice(Number(bin.Id), bin.Name))],
            mode.Source is { } source ? new PrinterOptionChoice(Number(source), Number(source)) : null);

        Add(options, QualityKey, "Quality", PrinterFeature.Quality,
            [.. facts.Resolutions.Distinct().OrderBy(resolution => resolution.Horizontal).ThenBy(resolution => resolution.Vertical).Select(resolution => Resolution(resolution.Horizontal, resolution.Vertical))],
            Quality(mode));

        return new PrinterDescription(facts.Duplex ? Sides(mode) : null, options);
    }

    public PrinterTicket Read(DeviceMode mode, PrinterDeviceFacts facts)
    {
        var description = Describe(mode, facts);
        return new PrinterTicket
        {
            Sides = description.Sides,
            Values = description.Options.ToDictionary(option => option.Key, option => option.Current, StringComparer.Ordinal),
            Native = mode.Bytes,
        };
    }

    public DeviceMode Apply(DeviceMode standard, PrinterTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(standard);
        ArgumentNullException.ThrowIfNull(ticket);
        var mode = DeviceMode.From(ticket.Native.Span) is { } kept && kept.SameDriver(standard) ? kept : standard;
        if (ticket.Sides is { } sides && (sides != PrintSides.OneSided || mode.Duplex is not null))
            mode = mode.WithDuplex(sides switch
            {
                PrintSides.LongEdge => DuplexVertical,
                PrintSides.ShortEdge => DuplexHorizontal,
                _ => Simplex,
            });
        if (ticket.Values.TryGetValue(ColorKey, out var color)) mode = mode.WithColor(color == Monochrome ? MonochromeValue : ColorValue);
        if (ticket.Values.TryGetValue(TrayKey, out var tray) && short.TryParse(tray, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var bin)) mode = mode.WithSource(bin);
        if (ticket.Values.TryGetValue(QualityKey, out var quality)) mode = WithQuality(mode, quality);
        return mode.WithSingleCopy();
    }

    private DeviceMode WithQuality(DeviceMode mode, string quality)
    {
        foreach (var (value, id) in NamedQualities)
            if (id == quality) return mode.WithQuality(value);
        var parts = quality.Split('x');
        return parts.Length == 2
            && short.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var horizontal)
            && short.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var vertical)
            ? mode.WithResolution(horizontal, vertical)
            : mode;
    }

    private void Add(List<PrinterOption> options, string key, string name, PrinterFeature feature, List<PrinterOptionChoice> choices, PrinterOptionChoice? current)
    {
        if (current is not null && choices.All(choice => choice.Id != current.Id)) choices.Insert(0, current);
        if (choices.Count > 1) options.Add(new PrinterOption(key, name, feature, choices, current?.Id ?? choices[0].Id));
    }

    private PrintSides Sides(DeviceMode mode) => mode.Duplex switch
    {
        DuplexVertical => PrintSides.LongEdge,
        DuplexHorizontal => PrintSides.ShortEdge,
        _ => PrintSides.OneSided,
    };

    private PrinterOptionChoice? Quality(DeviceMode mode)
    {
        if (mode.Quality is not { } quality || quality == 0) return null;
        if (quality > 0) return Resolution(quality, mode.VerticalResolution is > 0 and { } vertical ? vertical : quality);
        var named = NamedQualities.FirstOrDefault(candidate => candidate.Value == quality);
        return named.Id is null ? null : new PrinterOptionChoice(named.Id, named.Id);
    }

    private PrinterOptionChoice Resolution(int horizontal, int vertical) =>
        new(Number(horizontal) + "x" + Number(vertical), horizontal == vertical ? Number(horizontal) + " dpi" : Number(horizontal) + " × " + Number(vertical) + " dpi");

    private string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

public sealed class WindowsPrinterSettings(IPrinterDriver driver, IDeviceModeTicket tickets, ILogger<WindowsPrinterSettings> logger) : IPrinterSettings
{
    public bool HasNativeDialog => true;

    public Task<OperationResult<PrinterDescription>> DescribeAsync(string printerId, CancellationToken ct = default) => Task.Run(() =>
    {
        var mode = driver.Mode(printerId);
        if (!mode.Succeeded) return Failure<PrinterDescription>("PRN020", printerId, mode.Diagnostics[0].Message);
        return OperationResult<PrinterDescription>.Ok(tickets.Describe(mode.Value!, driver.Facts(printerId)));
    }, ct);

    public async Task<OperationResult<PrinterTicket?>> EditAsync(string printerId, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var standard = await Task.Run(() => driver.Mode(printerId), ct).ConfigureAwait(false);
        if (!standard.Succeeded) return Failure<PrinterTicket?>("PRN020", printerId, standard.Diagnostics[0].Message);
        var given = tickets.Apply(standard.Value!, ticket);
        var edited = await driver.EditAsync(printerId, given, owner).ConfigureAwait(false);
        if (!edited.Succeeded) return Failure<PrinterTicket?>("PRN021", printerId, edited.Diagnostics[0].Message);
        if (edited.Value is not { } mode) return OperationResult<PrinterTicket?>.Ok(null);
        var facts = await Task.Run(() => driver.Facts(printerId), ct).ConfigureAwait(false);
        var read = tickets.Read(mode, facts);
        return OperationResult<PrinterTicket?>.Ok(mode.Orientation != given.Orientation ? read with { Orientation = mode.Orientation } : read);
    }

    private OperationResult<T> Failure<T>(string code, string printer, string reason)
    {
        logger.LogWarning("The settings of printer {Printer} are not available ({Code}): {Reason}", printer, code, reason);
        return OperationResult<T>.Fail(Diagnostic.Error(code, reason).With(printer, reason));
    }
}
