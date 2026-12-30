using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Foundation.Pages;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record PrintTarget(string Id, string Name, bool IsDefault);

public sealed record PrintChoice(string? PrinterId, bool ToFile, PrintJobOptions Options)
{
    public PrintContent Content { get; init; } = new(0, Options.Comments, false);

    public PrinterTicket Ticket { get; init; } = new();
}

public sealed record PrintPromptRequest(
    IReadOnlyList<PrintTarget> Targets,
    PrintCapabilities Capabilities,
    Func<PrintContent, IPrintableDocument> Source,
    IPrintImposition Imposition,
    IPageRangeParser Ranges)
{
    public int InitialCopies { get; init; } = 1;

    public IPrinterConfiguration? Configuration { get; init; }

    public bool SupportsComments { get; init; }

    public bool InitialComments { get; init; }

    public bool SupportsMarkup { get; init; }

    public bool InitialMarkup { get; init; }

    public IReadOnlyList<PaperSize> Papers { get; init; } = [];

    public PrintProfile Profile { get; init; } = new(string.Empty, []);

    public bool InitialCollate { get; init; } = true;

    public Action<PrintChoice>? SaveDefaults { get; init; }

    public Action? ExportPdf { get; init; }

    public bool SetupOnly { get; init; }
}

public sealed class PrintSurfaceView : UserControl, IDialogContent, IDialogFooterOwner, IDialogInitialFocus
{
    private const double FormWidth = 340;

    private static readonly int[] PerSheet = [1, 2, 4, 6, 9, 16];

    private readonly PrintPromptRequest _request;
    private readonly ITextCatalog _texts;
    private readonly ComboBox _printer = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumberBox _copies;
    private readonly CheckBox _collate = new() { IsChecked = true };
    private readonly TextBox _range = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _rangeError = new() { IsVisible = false, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly ComboBox _subset = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _reverse = new();
    private readonly ComboBox _perSheet = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _order = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _borders = new();
    private readonly CheckBox _brochure = new();
    private readonly ComboBox _paper = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _orientation = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly PrintPrinterSection _device;
    private readonly CheckBox _comments = new();
    private readonly CheckBox _markup = new();
    private readonly ComboBox _layout = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _hidden = new();
    private readonly CheckBox _graphics = new() { IsChecked = true };
    private readonly CheckBox _black = new();
    private readonly PrintPreviewPane _sheet;
    private readonly PulseOffice.UI.Controls.Printing.PrintScalingSection? _scaling;
    private readonly Button _confirm;
    private IPrintableDocument? _imposed;
    private PrintContent? _contentBuilt;
    private IPrintableDocument? _source;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public Avalonia.Input.InputElement? InitialFocus => _focusPages ? _sheet : _printer;

    public PrintPreviewPane Pages => _sheet;

    public IPrintableDocument? Imposed => _imposed;

    private readonly bool _focusPages;

    public PrintSurfaceView(PrintPromptRequest request, ITextCatalog texts, IPageCanvasFactory canvases, bool focusPages = false)
    {
        _focusPages = focusPages;
        _sheet = new PrintPreviewPane(texts, canvases) { MinHeight = 320 }.Sized(PrintPreviewPane.MinWidthProperty, m => m.Scaled(260));
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        var parts = new DialogParts(null);

        _printer.ItemsSource = request.Targets.Select(target => target.Name).Append(texts["print.toPdf"]).ToList();
        _printer.SelectedIndex = request.Targets.Count == 0 ? 0 : Math.Max(request.Targets.ToList().FindIndex(target => target.IsDefault), 0);
        _copies = new NumberBox(new NumberEntry(new NumericBounds(1, 999), true, System.Globalization.CultureInfo.CurrentCulture), request.InitialCopies);
        Avalonia.Automation.AutomationProperties.SetName(_copies, texts["print.copies"]);
        _range.HoldsCodeOnceFilled().PlaceholderText = texts.Isolated(texts["print.range.all"]);
        _rangeError.Text = texts["print.range.invalid"];
        _rangeError.Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
        _subset.ItemsSource = new[] { texts["print.subset.all"], texts["print.subset.odd"], texts["print.subset.even"] };
        _subset.SelectedIndex = 0;
        _perSheet.ItemsSource = PerSheet.Select(count => count.ToString(System.Globalization.CultureInfo.CurrentCulture)).ToList();
        _perSheet.SelectedIndex = 0;
        _order.ItemsSource = new[] { texts["print.order.across"], texts["print.order.down"] };
        _order.SelectedIndex = 0;
        _device = new PrintPrinterSection(request.Configuration, request.Capabilities, texts);
        _device.Changed += (_, _) => Update();
        _device.OrientationChosen += (_, orientation) => _orientation.SelectedIndex = orientation == PrintOrientation.Landscape ? 2 : 1;
        _comments.IsChecked = request.InitialComments;
        _markup.IsChecked = request.InitialMarkup;
        _collate.IsChecked = request.InitialCollate;
        Avalonia.Automation.AutomationProperties.SetName(_printer, texts["print.printer"]);
        Avalonia.Automation.AutomationProperties.SetName(_range, texts["print.range"]);
        _paper.ItemsSource = request.Papers.Select(PaperName).Prepend(texts["print.paper.document"]).ToList();
        _paper.SelectedIndex = 0;
        _orientation.ItemsSource = new[] { texts["print.orientation.automatic"], texts["print.orientation.portrait"], texts["print.orientation.landscape"] };
        _orientation.SelectedIndex = 0;

        _layout.ItemsSource = request.Profile.Layouts;
        _layout.SelectedIndex = request.Profile.Layouts.Count == 0 ? -1 : Math.Clamp(request.Profile.InitialLayout, 0, request.Profile.Layouts.Count - 1);

        var form = new StackPanel().Sized(StackPanel.MinWidthProperty, m => m.Scaled(300))
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0));
        form.Children.Add(Section(texts["print.section.printer"],
            [parts.Field(texts["print.printer.name"], _printer), _device.Properties,
            Row(parts.Field(texts["print.copies"], _copies), Check(_collate, texts["print.collate"])), .. _device.Fields]));
        form.Children.Add(Section(texts["print.section.pages"],
            request.Profile.Layouts.Count > 1 ? parts.Field(request.Profile.LayoutLabel, _layout) : new Border(),
            request.Profile.IncludeHiddenLabel is { } hidden ? Check(_hidden, hidden) : new Border(),
            parts.Field(texts["print.range"], _range), _rangeError,
            parts.Field(texts["print.subset"], _subset),
            Check(_reverse, texts["print.reverse"])));
        form.Children.Add(Section(texts["print.section.layout"],
            parts.Field(texts["print.paper"], _paper),
            parts.Field(texts["print.orientation"], _orientation),
            parts.Field(texts["print.perSheet"], _perSheet),
            parts.Field(texts["print.order"], _order),
            Check(_borders, texts["print.borders"]),
            Check(_brochure, texts["print.brochure"])));
        if (request.Profile.InitialScaling is { } scaling)
        {
            _scaling = new PulseOffice.UI.Controls.Printing.PrintScalingSection(scaling, texts);
            _scaling.ScalingChanged += (_, _) => Update();
            form.Children.Add(Section(texts["page.section.scaling"], [.. _scaling.Fields]));
        }
        var content = Section(texts["print.section.content"],
            Check(_graphics, texts["print.graphics"]),
            Check(_black, texts["print.blackText"]));
        if (request.SupportsMarkup) ((StackPanel)((Border)content).Child!).Children.Add(Check(_markup, texts["print.markup"]));
        if (request.SupportsComments) ((StackPanel)((Border)content).Child!).Children.Add(Check(_comments, texts["print.comments"]));
        form.Children.Add(content);

        var grid = new Grid().SizedColumns("Auto,16,*");
        var scroller = new ScrollViewer
        {
            Content = form,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        }.Sized(ScrollViewer.WidthProperty, m => FormWidth * m.DialogScale);
        Grid.SetColumn(scroller, 0);
        Grid.SetColumn(_sheet, 2);
        grid.Children.Add(scroller);
        grid.Children.Add(_sheet);
        Content = grid;

        var footer = new DialogFooter()
            .WithCancel(texts["print.close"], () => Completed?.Invoke(this, null));
        if (request.SaveDefaults is { } save && !request.SetupOnly)
            footer = footer.WithAction(texts["print.saveDefaults"], () => save(Choice()));
        if (request.ExportPdf is { } export && !request.SetupOnly)
            footer = footer.WithAction(texts["print.exportPdf"], () =>
            {
                Completed?.Invoke(this, null);
                export();
            });
        footer = footer.WithAction(texts[request.SetupOnly ? "print.saveDefaults" : "print.confirm"], Confirm, out _confirm, primary: true);
        if (!request.Capabilities.NativeCopies) footer = footer.WithNote(texts["print.renderedPages"]);
        Footer = footer;

        foreach (var box in new[] { _collate, _reverse, _borders, _brochure, _comments, _markup, _graphics, _black, _hidden })
            box.IsCheckedChanged += (_, _) => Update();
        foreach (var combo in new[] { _paper, _orientation, _subset, _perSheet, _order, _layout })
            combo.SelectionChanged += (_, _) => Update();
        _printer.SelectionChanged += (_, _) => ChoosePrinter();
        _copies.ValueCommitted += (_, _) => Update();
        _range.TextChanged += (_, _) => Update();
        ChoosePrinter();
    }

    public PrintPrinterSection Device => _device;

    private void ChoosePrinter()
    {
        _ = _device.ChooseAsync(PrinterId);
        Update();
    }

    private string? PrinterId => _printer.SelectedIndex >= 0 && _printer.SelectedIndex < _request.Targets.Count ? _request.Targets[_printer.SelectedIndex].Id : null;

    private PrintJobOptions Options() => new()
    {
        Paper = _paper.SelectedIndex > 0 && _paper.SelectedIndex <= _request.Papers.Count ? _request.Papers[_paper.SelectedIndex - 1].Size : null,
        Orientation = (SheetOrientation)Math.Max(0, _orientation.SelectedIndex),
        PageRange = string.IsNullOrWhiteSpace(_range.Text) ? null : _range.Text.Trim(),
        Subset = (PageSubset)Math.Max(0, _subset.SelectedIndex),
        Reverse = _reverse.IsChecked == true,
        Copies = (int)_copies.Value,
        Collate = _collate.IsChecked == true,
        PagesPerSheet = PerSheet[Math.Max(0, _perSheet.SelectedIndex)],
        Order = (SheetOrder)Math.Max(0, _order.SelectedIndex),
        SheetBorders = _borders.IsChecked == true,
        Brochure = _brochure.IsChecked == true,
        Duplex = _device.Duplex,
        Graphics = _graphics.IsChecked == true,
        BlackText = _black.IsChecked == true,
        Comments = _request.SupportsComments && _comments.IsChecked == true,
    };

    private void Update()
    {
        var options = Options();
        _perSheet.IsEnabled = !options.Brochure;
        _order.IsEnabled = !options.Brochure && options.PagesPerSheet > 1;
        _orientation.IsEnabled = !options.Brochure;
        _device.Brochure = options.Brochure;
        _collate.IsEnabled = options.Copies > 1;
        var content = ChosenContent(options);
        if (_source is null || _contentBuilt != content)
        {
            _source = _request.Source(content);
            _contentBuilt = content;
        }
        var valid = _request.Ranges.Parse(options.PageRange, _source.PageCount) is { Count: > 0 }
            && _request.Imposition.SelectedPages(_source, options).Count > 0;
        _rangeError.IsVisible = !valid;
        _confirm.IsEnabled = valid;
        if (!valid) return;
        _imposed = _request.Imposition.Impose(_source, options with { Copies = 1 }, nativeCopies: true);
        _sheet.Document = _imposed;
    }

    public string? RangeText
    {
        get => _range.Text;
        set => _range.Text = value;
    }

    public bool CanPrint => _confirm.IsEnabled;

    public void Confirm()
    {
        _copies.Read();
        Completed?.Invoke(this, Choice());
    }

    private PrintChoice Choice()
    {
        var options = Options();
        return new PrintChoice(PrinterId, PrinterId is null, options) { Content = ChosenContent(options), Ticket = _device.Ticket };
    }

    private PrintContent ChosenContent(PrintJobOptions options) =>
        new(Math.Max(0, _layout.SelectedIndex), options.Comments, _request.Profile.IncludeHiddenLabel is not null && _hidden.IsChecked == true)
        {
            Scaling = _scaling?.Chosen,
            Markup = _request.SupportsMarkup ? _markup.IsChecked == true : null,
        };

    public PulseOffice.UI.Controls.Printing.PrintScalingSection? Scaling => _scaling;

    private string PaperName(PaperSize paper) =>
        _texts.Format("print.paper.size", paper.Id.ToUpperInvariant(), (paper.Size.Width.ToCentimeters() * 10).ToString("0", System.Globalization.CultureInfo.CurrentCulture), (paper.Size.Height.ToCentimeters() * 10).ToString("0", System.Globalization.CultureInfo.CurrentCulture));

    private Control Section(string title, params Control[] children)
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        stack.Children.Add(new TextBlock { Text = title, FontWeight = Avalonia.Media.FontWeight.SemiBold }.Sized(TextBlock.FontSizeProperty, m => m.FontSize));
        foreach (var child in children) stack.Children.Add(child);
        return new Border { Child = stack };
    }

    private Control Row(Control left, Control right)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,*") };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        right.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private Control Check(CheckBox box, string label)
    {
        box.Content = label;
        return box;
    }
}
