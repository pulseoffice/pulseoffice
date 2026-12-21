using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Printing;

public sealed class PrinterSettingsView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly PrinterDescription _description;
    private readonly PrinterTicket _ticket;
    private readonly ComboBox? _sides;
    private readonly List<(PrinterOption Option, ComboBox Box)> _boxes = [];

    public PrinterSettingsView(PrinterDescription description, PrinterTicket ticket, IPrinterOptionNames names, ITextCatalog texts)
    {
        _description = description ?? throw new ArgumentNullException(nameof(description));
        _ticket = description.Admit(ticket);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(texts);

        var parts = new DialogParts(null);
        var fields = new UniformGrid { Columns = 2 }
            .Sized(UniformGrid.ColumnSpacingProperty, m => m.SpacingLarge)
            .Sized(UniformGrid.RowSpacingProperty, m => m.SpacingMedium)
            .Sized(UniformGrid.MarginProperty, m => new Thickness(0, 0, m.SpacingLarge, 0));

        if (description.Sides is not null)
        {
            _sides = Box(texts["print.duplex"], [texts["print.duplex.none"], texts["print.duplex.long"], texts["print.duplex.short"]]);
            fields.Children.Add(parts.Field(texts["print.duplex"], _sides));
        }

        foreach (var option in description.Options.OrderBy(option => option.Feature))
        {
            var name = names.Of(option);
            var box = Box(name, [.. option.Choices.Select(names.Of)]);
            _boxes.Add((option, box));
            fields.Children.Add(parts.Field(name, box));
        }

        Show(_ticket);
        Content = new ScrollViewer
        {
            Content = fields,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["printer.settings.reset"], () => Show(new PrinterTicket()))
            .WithAction(texts["prompt.confirm"], () => Completed?.Invoke(this, Chosen), primary: true);
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public PrinterTicket Chosen
    {
        get
        {
            var values = _boxes.Where(entry => entry.Box.SelectedIndex >= 0)
                .Select(entry => (entry.Option, entry.Option.Choices[entry.Box.SelectedIndex].Id))
                .Where(entry => entry.Id != entry.Option.Current)
                .ToDictionary(entry => entry.Option.Key, entry => entry.Id, StringComparer.Ordinal);
            return _ticket with { Sides = _sides is null ? null : (PrintSides)Math.Max(0, _sides.SelectedIndex), Values = values };
        }
    }

    public void Choose(string key, string choice)
    {
        foreach (var (option, box) in _boxes)
            if (option.Key == key) box.SelectedIndex = option.Choices.ToList().FindIndex(candidate => candidate.Id == choice);
    }

    private void Show(PrinterTicket ticket)
    {
        if (_sides is not null) _sides.SelectedIndex = (int)(ticket.Sides ?? _description.Sides ?? PrintSides.OneSided);
        foreach (var (option, _) in _boxes) Choose(option.Key, ticket.Values.GetValueOrDefault(option.Key, option.Current));
    }

    private ComboBox Box(string name, IReadOnlyList<string> items)
    {
        var box = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items };
        AutomationProperties.SetName(box, name);
        return box;
    }
}
