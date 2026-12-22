using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public enum PrinterFeature
{
    Color,
    Tray,
    Quality,
    Other,
}

public sealed record PrinterOptionChoice(string Id, string Name);

public sealed record PrinterOption(string Key, string Name, PrinterFeature Feature, IReadOnlyList<PrinterOptionChoice> Choices, string Current);

public sealed record PrinterDescription(PrintSides? Sides, IReadOnlyList<PrinterOption> Options)
{
    public bool IsEmpty => Sides is null && Options.Count == 0;

    public PrinterOption? For(PrinterFeature feature) => Options.FirstOrDefault(option => option.Feature == feature);

    public PrinterTicket Admit(PrinterTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return ticket with
        {
            Sides = Sides is null ? null : ticket.Sides,
            Values = ticket.Values
                .Where(value => Options.Any(option => option.Key == value.Key && option.Choices.Any(choice => choice.Id == value.Value)))
                .ToDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal),
        };
    }
}

public sealed record PrinterTicket
{
    public PrintSides? Sides { get; init; }

    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public ReadOnlyMemory<byte> Native { get; init; }

    public PrintOrientation? Orientation { get; init; }

    public PrinterTicket With(string key, string value) =>
        this with { Values = new Dictionary<string, string>(Values, StringComparer.Ordinal) { [key] = value } };
}

public interface IPrinterSettings
{
    bool HasNativeDialog { get; }

    Task<OperationResult<PrinterDescription>> DescribeAsync(string printerId, CancellationToken ct = default);

    Task<OperationResult<PrinterTicket?>> EditAsync(string printerId, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default);
}

public sealed class UnavailablePrinterSettings : IPrinterSettings
{
    public bool HasNativeDialog => false;

    public Task<OperationResult<PrinterDescription>> DescribeAsync(string printerId, CancellationToken ct = default) =>
        Task.FromResult(OperationResult<PrinterDescription>.Ok(new PrinterDescription(null, [])));

    public Task<OperationResult<PrinterTicket?>> EditAsync(string printerId, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default) =>
        Task.FromResult(OperationResult<PrinterTicket?>.Ok(null));
}
