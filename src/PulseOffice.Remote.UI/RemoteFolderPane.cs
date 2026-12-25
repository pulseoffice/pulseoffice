using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Navigation;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Remote.UI;

public sealed class RemoteFolderPane : UserControl
{
    private readonly SearchFolding _folding = new();

    private const string Columns = "Auto,*,104,72";

    private readonly IRemoteStorageProvider _storages;
    private readonly ITextCatalog _texts;
    private readonly IInterfaceCulture _culture;
    private readonly IDiagnosticTexts _diagnostics;
    private readonly IIconCatalog _icons;
    private readonly ListBox _entries = new();
    private readonly List<RemoteEntry> _listed = [];
    private readonly List<RemoteEntry> _visible = [];
    private CancellationTokenSource? _reading;

    public RemoteFolderPane(
        IRemoteStorageProvider storages, ITextCatalog texts, IDiagnosticTexts diagnostics, IIconCatalog icons)
    {
        _storages = storages;
        _texts = texts;
        _culture = new InterfaceCulture(texts);
        _diagnostics = diagnostics;
        _icons = icons;

        State = new ListStateView(icons);
        Breadcrumb = new BreadcrumbBar(texts["remote.location"]);
        Breadcrumb.SegmentChosen += (_, index) => Navigate(string.Concat(Breadcrumb.Segments.Skip(1).Take(index).Select(part => "/" + part)));

        Filter = new PanelSearchBox(icons, texts["remote.filter"]) { VerticalAlignment = VerticalAlignment.Center }.Sized(PanelSearchBox.WidthProperty, m => m.Scaled(180));
        Filter.TextChanged += (_, _) =>
        {
            if (State.State is not (ListState.Loading or ListState.Error)) ShowListed();
        };
        Filter.Descend += (_, _) =>
        {
            if (_visible.Count == 0) return;
            if (_entries.SelectedIndex < 0) _entries.SelectedIndex = 0;
            _entries.Focus(NavigationMethod.Directional);
        };

        _entries.Classes.Add("compact");
        _entries.Background = Brushes.Transparent;
        _entries.BorderThickness = default;
        AutomationProperties.SetName(_entries, texts["remote.files"]);
        _entries.SelectionChanged += (_, _) => SelectionChanged?.Invoke(this, EventArgs.Empty);
        _entries.DoubleTapped += (_, _) => Activate();
        _entries.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter) Activate();
            else if (args.Key == Key.Back) Up();
            else return;
            args.Handled = true;
        };
        _entries.ContainerPrepared += (_, args) =>
        {
            if (args.Index >= 0 && args.Index < _visible.Count)
                AutomationProperties.SetName(args.Container, Spoken(_visible[args.Index]));
        };

        var bar = new DockPanel().Sized(DockPanel.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall));
        DockPanel.SetDock(Filter, Dock.Right);
        bar.Children.Add(Filter);
        bar.Children.Add(Breadcrumb);

        var header = Row(
            null,
            Heading(texts["remote.column.name"], TextAlignment.Start),
            Heading(texts["remote.column.modified"], TextAlignment.End),
            Heading(texts["remote.column.size"], TextAlignment.End));
        header.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingSmall + 1, m.SpacingSmall / 2, m.SpacingSmall + 1, m.SpacingSmall / 2));

        var rule = new Border { Height = 1 }.Themed(Border.BackgroundProperty, Palette.Keys.Border);

        var body = new Panel { Children = { _entries, State } };
        var table = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(rule, Dock.Top);
        table.Children.Add(header);
        table.Children.Add(rule);
        table.Children.Add(body);

        var frame = new Border
        {
            Child = table,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        frame.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        frame.Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        var layout = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        layout.Children.Add(bar);
        layout.Children.Add(frame);
        Content = layout;
    }

    public event EventHandler? SelectionChanged;

    public event EventHandler<RemoteEntry>? FileActivated;

    public BreadcrumbBar Breadcrumb { get; }

    public PanelSearchBox Filter { get; }

    public ListStateView State { get; }

    public ListBox Entries => _entries;

    public RemoteConnection? Connection { get; private set; }

    public string Path { get; private set; } = "/";

    public IReadOnlyList<RemoteEntry> Visible => _visible;

    public RemoteEntry? Selected =>
        _entries.SelectedIndex >= 0 && _entries.SelectedIndex < _visible.Count ? _visible[_entries.SelectedIndex] : null;

    public void Clear(RemoteConnection? connection)
    {
        _reading?.Cancel();
        Connection = connection;
        Path = "/";
        _listed.Clear();
        Breadcrumb.Show(connection is null ? [] : [connection.Name]);
        ShowListed();
    }

    public async Task BrowseAsync(RemoteConnection connection, string path)
    {
        _reading?.Cancel();
        var reading = _reading = new CancellationTokenSource();

        Connection = connection;
        Path = path.Length == 0 ? "/" : path;
        Breadcrumb.Show([connection.Name, .. Path.Split('/', StringSplitOptions.RemoveEmptyEntries)]);
        Filter.Clear();
        _listed.Clear();
        _visible.Clear();
        _entries.ItemsSource = Array.Empty<Control>();
        State.ShowLoading(_texts.Format("remote.loading", Breadcrumb.Segments[^1]));

        var listing = await _storages.For(connection.Protocol).ListAsync(connection, Path, reading.Token).ConfigureAwait(true);
        if (reading.IsCancellationRequested) return;

        if (!listing.Succeeded)
        {
            State.ShowError(_texts["remote.readFailed"], _diagnostics.Describe(listing.Diagnostics[0]), _texts["remote.retry"], () => Navigate(Path));
            return;
        }

        _listed.AddRange(listing.Value!.OrderByDescending(entry => entry.IsFolder)
            .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase));
        ShowListed();
        if (_visible.Count > 0) _entries.SelectedIndex = -1;
    }

    public void Up()
    {
        if (Connection is null || Path == "/") return;
        var trimmed = Path.TrimEnd('/');
        var separator = trimmed.LastIndexOf('/');
        Navigate(separator <= 0 ? "/" : trimmed[..separator]);
    }

    private void Navigate(string path)
    {
        if (Connection is { } connection) _ = Guarded(BrowseAsync(connection, path.Length == 0 ? "/" : path));
    }

    private async Task Guarded(Task work)
    {
        try
        {
            await work.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            State.ShowError(_texts["remote.readFailed"], _texts.Format("remote.unexpected", ex.Message), _texts["remote.retry"], () => Navigate(Path));
        }
    }

    private void Activate()
    {
        if (Selected is not { } entry) return;
        if (entry.IsFolder) Navigate(entry.Path);
        else FileActivated?.Invoke(this, entry);
    }

    private void ShowListed()
    {
        var filter = _folding.Query(Filter.Text);
        _visible.Clear();
        _visible.AddRange(filter.IsEmpty
            ? _listed
            : _listed.Where(entry => filter.Finds(entry.Name)));
        _entries.ItemsSource = _visible.Select(EntryRow).ToList();

        if (Connection is null) return;
        if (_listed.Count == 0) State.ShowEmpty("ui.folder", string.Empty, _texts["remote.empty"]);
        else if (_visible.Count == 0) State.ShowEmpty("ui.search", string.Empty, _texts["remote.noMatch"]);
        else State.Hide();
    }

    private string Spoken(RemoteEntry entry) =>
        entry.IsFolder
            ? $"{entry.Name}, {_texts["remote.folder"]}"
            : $"{entry.Name}, {Size(entry.Size)}, {Moment(entry)}";

    private Control EntryRow(RemoteEntry entry) => Row(
        _icons.Find(entry.IsFolder ? "ui.folder" : "ui.file") is { } geometry
            ? new IconView(geometry, m => m.IconSize) { VerticalAlignment = VerticalAlignment.Center }
                .Themed(IconView.ForegroundProperty, entry.IsFolder ? Palette.Keys.Info : Palette.Keys.TextSecondary)
            : null,
        new TextBlock { Text = entry.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize),
        Secondary(Moment(entry)),
        Secondary(entry.IsFolder ? string.Empty : Size(entry.Size)));

    private Grid Row(Control? icon, Control name, Control modified, Control size)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns) }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);
        var slot = icon ?? new Border().Sized(Border.WidthProperty, m => m.IconSize);
        Grid.SetColumn(name, 1);
        Grid.SetColumn(modified, 2);
        Grid.SetColumn(size, 3);
        row.Children.Add(slot);
        row.Children.Add(name);
        row.Children.Add(modified);
        row.Children.Add(size);
        return row;
    }

    private TextBlock Heading(string text, TextAlignment alignment) => new TextBlock
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
        TextAlignment = alignment,
        TextTrimming = TextTrimming.CharacterEllipsis,
    }.Sized(TextBlock.FontSizeProperty, m => Math.Max(9, m.FontSizeSmall)).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private TextBlock Secondary(string text) => new TextBlock
    {
        Text = text,
        VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.End,
        TextTrimming = TextTrimming.CharacterEllipsis,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private string Moment(RemoteEntry entry) =>
        entry.Modified is { } when ? when.LocalDateTime.ToString("d MMM yyyy", _culture.Culture) : string.Empty;

    private string Size(long bytes) => bytes switch
    {
        < 1024 => _texts.Format("remote.size.bytes", bytes),
        < 1024 * 1024 => _texts.Format("remote.size.kilobytes", Math.Round(bytes / 1024.0)),
        _ => _texts.Format("remote.size.megabytes", Math.Round(bytes / (1024.0 * 1024), 1)),
    };
}
