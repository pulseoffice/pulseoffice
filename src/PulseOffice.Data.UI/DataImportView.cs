using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Document.Data;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Data.UI;

public sealed record DataImportChoice(
    string DisplayName, DataQuerySource Query, DataSnapshot Preview, bool IncludeHeaders);

public sealed class DataImportView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly IConnectionDirectory _connections;
    private readonly DatabaseProviderRegistry _providers;
    private readonly IDataTableLoader _loader;
    private readonly ITextCatalog _texts;
    private readonly IDiagnosticTexts _diagnostics;
    private readonly IDialogParts _parts;

    private readonly ListBox _connection = new();
    private readonly IIconCatalog? _icons;
    private readonly IDatabaseProviderNames _providerNames;
    private readonly ListBox _tables = new();
    private readonly TextBox _sql = new TextBox { AcceptsReturn = true }.Sized(TextBox.HeightProperty, m => m.Scaled(76));
    private readonly TextBlock _advanceHint = new() { IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
    private readonly CheckBox _headers = new() { IsChecked = true };
    private readonly TextBlock _outcome = new() { TextWrapping = TextWrapping.Wrap };
    private readonly DataPreviewControl _preview;

    private DataSnapshot _snapshot = DataSnapshot.Empty;
    private (string Connection, string Sql)? _previewed;
    private CancellationTokenSource? _listing;

    public event EventHandler<object?>? Completed;

    public Avalonia.Controls.Control? Footer { get; private set; }

    private readonly bool _stacked;

    public DataImportView(
        IConnectionDirectory connections,
        DatabaseProviderRegistry providers,
        IDataTableLoader loader,
        ITextCatalog texts,
        IDiagnosticTexts diagnostics,
        IIconCatalog? icons = null,
        IDatabaseProviderNames? providerNames = null,
        bool stacked = false)
    {
        _stacked = stacked;
        _providerNames = providerNames ?? new DatabaseProviderNames();
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _icons = icons;
        _parts = new DialogParts(icons);
        _preview = new DataPreviewControl(new DataTableRenderer(texts));

        Content = Build();
        LoadConnections();
    }

    private Control Build()
    {
        Footer = new DialogFooter()
            .WithCancel(_texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(_texts["data.import.insert"], Confirm, primary: true);

        var sidebar = Sidebar();
        if (_stacked)
        {
            sidebar.Sized(Avalonia.Layout.Layoutable.HeightProperty, m => m.Scaled(150));
            _outcome.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
            _outcome.TextWrapping = TextWrapping.Wrap;
            _outcome.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            var query = QueryArea();
            query.Sized(Control.HeightProperty, m => 420 * m.DialogScale);
            return new StackPanel { Children = { sidebar, query, _outcome } }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        }

        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
        }.SizedColumns("200,*").Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        Grid.SetColumn(sidebar, 0);
        Grid.SetRowSpan(sidebar, 2);

        var queryArea = QueryArea();
        Grid.SetColumn(queryArea, 1);

        _outcome.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _outcome.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        _outcome.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        Grid.SetColumn(_outcome, 1);
        Grid.SetRow(_outcome, 1);

        layout.Children.Add(sidebar);
        layout.Children.Add(queryArea);
        layout.Children.Add(_outcome);

        return new PulseOffice.UI.Controls.Dialogs.PreferredHeight(layout, 420);
    }

    private Control Sidebar()
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };

        var caption = _parts.Caption(_texts["data.connections.list"]);

        _connection.Classes.Add("compact");
        _connection.SelectionChanged += async (_, _) => await ListTablesAsync().ConfigureAwait(true);

        Grid.SetRow(caption, 0);
        var connections = new PanelListFrame(_connection);
        Grid.SetRow(connections, 1);

        layout.Children.Add(caption);
        layout.Children.Add(connections);

        return layout;
    }

    private Control QueryArea()
    {
        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,120,Auto,Auto,Auto,Auto,*"),
        };

        var tables = _parts.Caption(_texts["data.import.tables"]);

        _tables.Classes.Add("compact");
        _tables.SelectionChanged += (_, _) =>
        {
            if (_tables.SelectedItem is string table)
                _sql.Text = $"SELECT * FROM {Quoted(table)}";
        };

        var sqlCaption = _parts.Caption(_texts["data.import.sql"]);
        sqlCaption.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, m.SpacingSmall / 2));

        _sql.FontFamily = new FontFamily("Menlo, Consolas, monospace");
        _sql.Sized(TextBox.FontSizeProperty, m => m.FontSize);

        var load = new Button { Content = _texts["data.import.load"] };
        load.Classes.Add("dialogQuiet");
        load.Click += (_, _) => _ = GuardedPreviewAsync();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));

        _headers.Content = _texts["data.import.headers"];
        _headers.VerticalAlignment = VerticalAlignment.Center;

        actions.Children.Add(load);
        actions.Children.Add(_headers);
        actions.Children.Add(_advanceHint);

        var previewCaption = _parts.Caption(_texts["data.import.preview"]);
        previewCaption.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, m.SpacingSmall / 2));

        var plate = new Border
        {
            Child = _preview,
            BorderThickness = new Thickness(1),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        plate.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        plate.Themed(Border.BackgroundProperty, Palette.Keys.Surface);
        plate.ClipToBounds = true;

        Grid.SetRow(tables, 0);
        var tableFrame = new PanelListFrame(_tables);
        Grid.SetRow(tableFrame, 1);
        Grid.SetRow(sqlCaption, 2);
        Grid.SetRow(_sql, 3);
        Grid.SetRow(actions, 4);
        Grid.SetRow(previewCaption, 5);
        Grid.SetRow(plate, 6);

        layout.Children.Add(tables);
        layout.Children.Add(tableFrame);
        layout.Children.Add(sqlCaption);
        layout.Children.Add(_sql);
        layout.Children.Add(actions);
        layout.Children.Add(previewCaption);
        layout.Children.Add(plate);

        return layout;
    }

    public string AdvanceHint => _advanceHint.IsVisible ? _advanceHint.Text ?? string.Empty : string.Empty;

    public void ShowAdvanceHint(string text)
    {
        _advanceHint.Text = text;
        _advanceHint.IsVisible = text.Length > 0;
        Avalonia.Automation.AutomationProperties.SetHelpText(_sql, text);
    }

    public string Outcome => _outcome.Text ?? string.Empty;

    public void Reload() => LoadConnections();

    private void LoadConnections()
    {
        _connection.ItemsSource = _connections.All.Select(connection => _parts.ListRow("ledger.data.provider", connection.DisplayName, _providerNames.Of(connection.Provider))).ToList();

        if (_connections.All.Count == 0)
        {
            _outcome.Text = _texts["data.connections.none"];
            return;
        }

        _connection.SelectedIndex = 0;
    }

    private ConnectionDescriptor? Chosen() =>
        _connection.SelectedIndex >= 0 && _connection.SelectedIndex < _connections.All.Count
            ? _connections.All[_connection.SelectedIndex]
            : null;

    private string Quoted(string table)
    {
        if (Chosen() is not { } connection || !_providers.IsAvailable(connection.Provider)) return table;

        var provider = _providers.Get(connection.Provider);
        return provider.QuoteListedTable(table);
    }

    private async Task ListTablesAsync()
    {
        _tables.ItemsSource = null;
        _listing?.Cancel();

        if (Chosen() is not { } connection || !_providers.IsAvailable(connection.Provider)) return;

        using var listing = new CancellationTokenSource();
        _listing = listing;

        try
        {
            var tables = await _providers.Get(connection.Provider)
                .ListTablesAsync(connection, listing.Token).ConfigureAwait(true);

            if (listing.IsCancellationRequested) return;

            _tables.ItemsSource = tables;
            _outcome.Text = string.Empty;
        }
        catch (OperationCanceledException) when (listing.IsCancellationRequested)
        {
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            if (!listing.IsCancellationRequested) _outcome.Text = failure.Message;
        }
        finally
        {
            if (ReferenceEquals(_listing, listing)) _listing = null;
        }
    }

    private async Task GuardedPreviewAsync()
    {
        try
        {
            await PreviewAsync().ConfigureAwait(true);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            _snapshot = DataSnapshot.Empty;
            _previewed = null;
            _preview.Show(DataSnapshot.Empty);
            _outcome.Text = $"{_texts["data.import.failed"]} {failure.Message}";
        }
    }

    private async Task PreviewAsync()
    {
        if (Chosen() is not { } connection) return;
        if (_sql.Text is not { Length: > 0 } sql) return;

        _outcome.Text = _texts["data.import.loading"];

        var loaded = await _loader.LoadAsync(
            new DataQuerySource { ConnectionId = connection.Id, Sql = sql, MaxRows = 200 }).ConfigureAwait(true);

        if (!loaded.Succeeded)
        {
            _snapshot = DataSnapshot.Empty;
            _previewed = null;
            _preview.Show(DataSnapshot.Empty);
            _outcome.Text = loaded.Diagnostics.FirstOrDefault() is { } diagnostic ? _diagnostics.Describe(diagnostic) : _texts["data.import.failed"];
            return;
        }

        _snapshot = loaded.Value!;
        _previewed = (connection.Id, sql);
        _preview.Show(_snapshot);
        _outcome.Text = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            _texts["data.import.rows"],
            _snapshot.Rows.Count,
            _snapshot.Columns.Count);
    }

    private void Confirm() => _ = ConfirmAsync();

    private async Task ConfirmAsync()
    {
        if (await ChoiceAsync().ConfigureAwait(true) is { } choice) Completed?.Invoke(this, choice);
    }

    public async Task<DataImportChoice?> ChoiceAsync()
    {
        if (Chosen() is not { } connection) return null;
        if (_sql.Text is not { Length: > 0 } sql) return null;

        if (_previewed != (connection.Id, sql)) await GuardedPreviewAsync().ConfigureAwait(true);
        if (_previewed != (connection.Id, sql) || _sql.Text != sql || Chosen()?.Id != connection.Id) return null;

        return new DataImportChoice(
            _tables.SelectedItem as string ?? connection.DisplayName,
            new DataQuerySource { ConnectionId = connection.Id, Sql = sql },
            _snapshot,
            _headers.IsChecked ?? true);
    }
}
