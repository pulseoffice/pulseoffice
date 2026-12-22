using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Printing;

public sealed class PrintPrinterSection
{
    private static readonly PrinterFeature[] Shown = [PrinterFeature.Color, PrinterFeature.Tray, PrinterFeature.Quality];

    private readonly IPrinterConfiguration? _configuration;
    private readonly PrintCapabilities _capabilities;
    private readonly ITextCatalog _texts;
    private readonly DialogParts _parts = new(null);
    private readonly ComboBox _duplex = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Control _duplexField;
    private readonly StackPanel _features;
    private readonly TextBlock _note;
    private readonly Button _properties;
    private readonly Dictionary<string, (PrinterReading Reading, PrinterTicket Ticket)> _known = new(StringComparer.Ordinal);
    private CancellationTokenSource? _reading;
    private string? _printer;
    private PrinterReading? _shown;
    private PrinterTicket _ticket = new();
    private string? _problem;
    private bool _brochure;
    private bool _filling;

    public PrintPrinterSection(IPrinterConfiguration? configuration, PrintCapabilities capabilities, ITextCatalog texts)
    {
        _configuration = configuration;
        _capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _duplex.ItemsSource = new[] { texts["print.duplex.none"], texts["print.duplex.long"], texts["print.duplex.short"] };
        _duplex.SelectedIndex = 0;
        AutomationProperties.SetName(_duplex, texts["print.duplex"]);
        _duplex.SelectionChanged += (_, _) => Change(ticket => ticket with { Sides = (PrintSides)Math.Max(0, _duplex.SelectedIndex) });
        _duplexField = _parts.Field(texts["print.duplex"], _duplex);
        _features = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _note = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _properties = _parts.Framed(texts["print.printer.properties"], () => _ = EditAsync());
        _properties.HorizontalAlignment = HorizontalAlignment.Left;
        Refresh();
    }

    public event EventHandler? Changed;

    public event EventHandler<PrintOrientation>? OrientationChosen;

    public Control Properties => _properties;

    public IReadOnlyList<Control> Fields => [_duplexField, _note, _features];

    public bool CanEdit => _properties.IsEnabled;

    public string? Note => _note.IsVisible ? _note.Text : null;

    public bool CanDuplex => _printer is not null && _capabilities.Duplex && (_shown?.Description is not { } known || known.Sides is not null || Unreported(known));

    public DuplexMode Duplex => CanDuplex ? (DuplexMode)Math.Max(0, _duplex.SelectedIndex) : DuplexMode.None;

    public PrinterTicket Ticket => (_shown?.Description is { } known ? known.Admit(_ticket) : _ticket) with
    {
        Sides = CanDuplex ? (PrintSides)Math.Max(0, _duplex.SelectedIndex) : null,
    };

    public bool Brochure
    {
        get => _brochure;
        set
        {
            _brochure = value;
            _duplex.IsEnabled = CanDuplex && !_brochure;
        }
    }

    public Task ChooseAsync(string? printerId)
    {
        if (printerId == _printer && _printer is not null) return Task.CompletedTask;
        _reading?.Cancel();
        _reading = null;
        _printer = printerId;
        _problem = null;
        if (printerId is null || _configuration is null)
        {
            _shown = null;
            _ticket = new PrinterTicket();
            Refresh();
            return Task.CompletedTask;
        }

        if (_known.TryGetValue(printerId, out var known))
        {
            (_shown, _ticket) = known;
            Refresh();
            return Task.CompletedTask;
        }

        _shown = null;
        _ticket = _configuration.Remembered(printerId);
        Refresh();
        return ReadAsync(_configuration, printerId);
    }

    public async Task EditAsync()
    {
        if (_configuration is not { } configuration || _printer is not { } printer || !_properties.IsEnabled) return;
        _properties.IsEnabled = false;
        var owner = TopLevel.GetTopLevel(_properties)?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        var edited = await configuration.EditAsync(printer, _shown?.Description ?? new PrinterDescription(null, []), Ticket, owner).ConfigureAwait(true);
        if (_printer != printer) return;
        _problem = edited.Problem;
        if (edited.Ticket is { } ticket) Keep(ticket with { Orientation = null });
        Refresh();
        if (edited.Ticket?.Orientation is { } orientation) OrientationChosen?.Invoke(this, orientation);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task ReadAsync(IPrinterConfiguration configuration, string printer)
    {
        using var reading = new CancellationTokenSource();
        _reading = reading;
        try
        {
            var read = await configuration.DescribeAsync(printer, reading.Token).ConfigureAwait(true);
            if (_printer != printer || reading.IsCancellationRequested) return;
            _shown = read;
            Keep(_ticket);
            Refresh();
            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_reading, reading)) _reading = null;
        }
    }

    private void Keep(PrinterTicket ticket)
    {
        _ticket = ticket;
        if (_printer is not null && _shown is not null) _known[_printer] = (_shown, ticket);
    }

    private void Change(Func<PrinterTicket, PrinterTicket> change)
    {
        if (_filling) return;
        Keep(change(_ticket));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool Unreported(PrinterDescription description) => description.IsEmpty && _configuration is not { HasNativeDialog: true };

    private void Refresh()
    {
        _filling = true;
        try
        {
            var description = _shown?.Description;
            _properties.IsVisible = _configuration is not null && _printer is not null;
            _properties.IsEnabled = _configuration is { } configuration && _printer is not null && _shown is not null
                && (configuration.HasNativeDialog || description is { IsEmpty: false });
            _duplexField.IsVisible = _printer is not null && _capabilities.Duplex;
            _duplex.IsEnabled = CanDuplex && !_brochure;
            _duplex.SelectedIndex = CanDuplex ? (int)(_ticket.Sides ?? description?.Sides ?? PrintSides.OneSided) : 0;
            Features(description);
            _note.Text = _problem ?? _shown?.Problem ?? (_shown is null || _printer is null ? null
                : description is not null && Unreported(description) ? _texts["printer.settings.none"]
                : description is { Sides: null } ? _texts["printer.settings.oneSided"]
                : null);
            _note.IsVisible = !string.IsNullOrEmpty(_note.Text);
        }
        finally
        {
            _filling = false;
        }
    }

    private void Features(PrinterDescription? description)
    {
        _features.Children.Clear();
        if (description is not null && _configuration is { } configuration)
            foreach (var option in Shown.Select(description.For).OfType<PrinterOption>())
            {
                var name = configuration.Names.Of(option);
                var chosen = _ticket.Values.GetValueOrDefault(option.Key, option.Current);
                var box = new ComboBox
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ItemsSource = option.Choices.Select(configuration.Names.Of).ToList(),
                    SelectedIndex = Math.Max(0, option.Choices.ToList().FindIndex(choice => choice.Id == chosen)),
                };
                AutomationProperties.SetName(box, name);
                box.SelectionChanged += (_, _) =>
                {
                    if (box.SelectedIndex >= 0) Change(ticket => ticket.With(option.Key, option.Choices[box.SelectedIndex].Id));
                };
                _features.Children.Add(_parts.Field(name, box));
            }

        _features.IsVisible = _features.Children.Count > 0;
    }
}
