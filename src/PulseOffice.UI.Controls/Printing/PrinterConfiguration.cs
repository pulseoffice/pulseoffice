using System.Text.RegularExpressions;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Printing;

public sealed record PrinterEdit(PrinterTicket? Ticket, string? Problem = null);

public sealed record PrinterReading(PrinterDescription? Description, string? Problem = null);

public interface IPrinterConfiguration
{
    bool HasNativeDialog { get; }

    IPrinterOptionNames Names { get; }

    PrinterTicket Remembered(string printerId);

    void Remember(string printerId, PrinterTicket ticket);

    Task<PrinterReading> DescribeAsync(string printerId, CancellationToken ct = default);

    Task<PrinterEdit> EditAsync(string printerId, PrinterDescription description, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default);
}

public sealed class PrinterConfiguration(
    IPrintServiceProvider printing,
    IPrinterTickets tickets,
    IDialogService dialogs,
    IPrinterOptionNames names,
    ITextCatalog texts,
    IDiagnosticTexts diagnostics) : IPrinterConfiguration
{
    public bool HasNativeDialog => printing.Current.Settings.HasNativeDialog;

    public IPrinterOptionNames Names => names;

    public PrinterTicket Remembered(string printerId) => tickets.For(printerId);

    public void Remember(string printerId, PrinterTicket ticket) => tickets.Remember(printerId, ticket);

    public async Task<PrinterReading> DescribeAsync(string printerId, CancellationToken ct = default)
    {
        var described = await printing.Current.Settings.DescribeAsync(printerId, ct).ConfigureAwait(true);
        return described.Succeeded ? new PrinterReading(described.Value) : new PrinterReading(null, Problem(described));
    }

    public async Task<PrinterEdit> EditAsync(string printerId, PrinterDescription description, PrinterTicket ticket, IntPtr owner, CancellationToken ct = default)
    {
        if (!HasNativeDialog)
            return new PrinterEdit(await dialogs.ShowAsync<PrinterTicket>(new PrinterSettingsView(description, ticket, names, texts),
                new DialogOptions { TitleKey = "printer.settings.title", PreferredWidth = 640 }, ct).ConfigureAwait(true));

        var edited = await printing.Current.Settings.EditAsync(printerId, ticket, owner, ct).ConfigureAwait(true);
        return edited.Succeeded ? new PrinterEdit(edited.Value) : new PrinterEdit(null, Problem(edited));
    }

    private string Problem<T>(OperationResult<T> result) => result.Diagnostics.Count > 0 ? diagnostics.Describe(result.Diagnostics[0]) : texts["printer.settings.none"];
}

public interface IPrinterOptionNames
{
    string Of(PrinterOption option);

    string Of(PrinterOptionChoice choice);
}

public sealed partial class PrinterOptionNames(ITextCatalog texts) : IPrinterOptionNames
{
    public string Of(PrinterOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        var key = "printer.option." + (option.Feature == PrinterFeature.Other ? option.Key : option.Feature.ToString()).ToLowerInvariant();
        return texts.Contains(key) ? texts[key] : option.Name;
    }

    public string Of(PrinterOptionChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (choice.Name != choice.Id) return choice.Name;
        var key = "printer.choice." + choice.Id.ToLowerInvariant();
        return texts.Contains(key) ? texts[key] : WordBoundary().Replace(choice.Id, " ");
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])|(?<=[a-z]{2})(?=[0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex WordBoundary();
}
