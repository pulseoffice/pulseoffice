using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Data.UI;

public sealed class ConnectionManagerView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly ILogger _logger;

    private readonly IConnectionDirectory _connections;
    private readonly DatabaseProviderRegistry _providers;
    private readonly IIconCatalog? _icons;
    private readonly ITextCatalog _texts;
    private readonly IDialogParts _parts;
    private readonly IReadOnlyList<DatabaseProviderKind> _kinds;

    private readonly IDatabaseProviderNames _providerNames;
    private readonly IConnectionIds _ids;

    private readonly ListBox _list = new();
    private readonly TextBox _name = new();
    private readonly ComboBox _provider = new();
    private readonly ComboBox _dsn = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly PulseOffice.Platform.IOdbcDataSources? _dataSources;
    private Control? _dsnField;

    private readonly IReadOnlyDictionary<DatabaseProviderKind, string> _examples = new Dictionary<DatabaseProviderKind, string>
    {
        [DatabaseProviderKind.Odbc] = "DSN={0}",
        [DatabaseProviderKind.SqlServer] = "Server=localhost;Database={0};TrustServerCertificate=True",
        [DatabaseProviderKind.PostgreSql] = "Host=localhost;Port=5432;Database={0}",
        [DatabaseProviderKind.MySql] = "Server=localhost;Port=3306;Database={0}",
        [DatabaseProviderKind.Sqlite] = "Data Source={0}.db",
    };

    private string Hint()
    {
        var kind = _provider.SelectedIndex >= 0 && _provider.SelectedIndex < _kinds.Count ? _kinds[_provider.SelectedIndex] : DatabaseProviderKind.PostgreSql;
        var example = string.Format(System.Globalization.CultureInfo.InvariantCulture, _examples[kind], _texts["data.connections.string.database"]);
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, _texts["data.connections.string.hint"], example);
    }
    private readonly TextBox _connectionString = new();
    private readonly TextBox _user = new();
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly IDatabaseProviderTraits _traits;
    private readonly PulseOffice.Platform.IFileDialogService? _files;
    private Control? _credentials;
    private Control? _browse;
    private const double OutcomeLines = 4;

    private Control? _test;

    private readonly TextBlock _outcome = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _caption = new();

    private string? _editing;
    private string? _removing;
    private readonly StackPanel _removal = new();
    private readonly TextBlock _removalQuestion = new();

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; private set; }

    public ConnectionManagerView(
        IConnectionDirectory connections,
        DatabaseProviderRegistry providers,
        ITextCatalog texts,
        IIconCatalog? icons = null,
        IDatabaseProviderNames? providerNames = null,
        IConnectionIds? ids = null,
        ILogger? logger = null,
        PulseOffice.Platform.IOdbcDataSources? dataSources = null,
        PulseOffice.Platform.IFileDialogService? files = null,
        IDatabaseProviderTraits? traits = null)
    {
        _files = files;
        _traits = traits ?? new DatabaseProviderTraits();
        _dataSources = dataSources;
        _logger = logger ?? NullLogger.Instance;
        _providerNames = providerNames ?? new DatabaseProviderNames();
        _ids = ids ?? new ConnectionIds();
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _icons = icons;
        _parts = new DialogParts(icons);
        _kinds = [.. Enum.GetValues<DatabaseProviderKind>().Where(_providers.IsAvailable)];

        Content = Build();

        Edit(null);
        Reload();
    }

    private Control Build()
    {
        Footer = new DialogFooter()
            .WithCancel(_texts["data.connections.close"], () => Completed?.Invoke(this, null));

        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
        }.SizedColumns("200,*").Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        var sidebar = Sidebar();
        Grid.SetColumn(sidebar, 0);
        Grid.SetRowSpan(sidebar, 2);

        var editor = Editor();
        Grid.SetColumn(editor, 1);

        _outcome.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _outcome.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var outcome = new ScrollViewer { Content = _outcome }
            .Sized(ScrollViewer.MaxHeightProperty, m => OutcomeLines * m.FontSizeSmall * 1.4)
            .Sized(ScrollViewer.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        Grid.SetColumn(outcome, 1);
        Grid.SetRow(outcome, 1);

        layout.Children.Add(sidebar);
        layout.Children.Add(editor);
        layout.Children.Add(outcome);

        return new PulseOffice.UI.Controls.Dialogs.PreferredHeight(layout, 400);
    }

    private Control Sidebar()
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") };

        var caption = new TextBlock
        {
            Text = _texts["data.connections.list"].ToUpperInvariant(),
            LetterSpacing = 0.6,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingSmall))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _list.SelectionChanged += (_, _) =>
        {
            AskRemoval(null);
            Edit(Selected());
        };
        _list.Classes.Add("compact");

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));

        actions.Children.Add(_parts.Quiet(_texts["data.connections.new"], "ui.add", () => Edit(null)));
        actions.Children.Add(_parts.Quiet(_texts["data.connections.remove"], "ui.close", () => AskRemoval(Selected())));

        _removalQuestion.TextWrapping = TextWrapping.Wrap;
        _removal.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _removal.Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        _removal.IsVisible = false;
        _removal.Children.Add(_removalQuestion);
        _removal.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                _parts.Accented(_texts["data.connections.remove"], () => _ = AttemptAsync(RemoveAsync)),
                _parts.Quiet(_texts["prompt.cancel"], null, () => AskRemoval(null)),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall));
        Grid.SetRow(_removal, 3);
        layout.Children.Add(_removal);

        Grid.SetRow(caption, 0);
        var frame = new PanelListFrame(_list);
        Grid.SetRow(frame, 1);
        Grid.SetRow(actions, 2);

        layout.Children.Add(caption);
        layout.Children.Add(frame);
        layout.Children.Add(actions);

        return layout;
    }

    private Control Editor()
    {
        var settings = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        _caption.FontWeight = FontWeight.SemiBold;
        _caption.Sized(TextBlock.FontSizeProperty, m => m.FontSize);

        _provider.ItemsSource = _kinds.Select(_providerNames.Of).ToList();
        _provider.SelectedIndex = _kinds.Count > 0 ? 0 : -1;
        _provider.HorizontalAlignment = HorizontalAlignment.Stretch;

        _connectionString.PlaceholderText = Hint();
        _provider.SelectionChanged += (_, _) =>
        {
            _connectionString.PlaceholderText = Hint();
            ShowDataSources();
            ShowProviderFields();
        };
        _dsn.SelectionChanged += (_, _) =>
        {
            if (_dsn.SelectedItem is string name) _connectionString.Text = "DSN=" + name;
        };

        var fields = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        fields.Children.Add(_parts.Field(_texts["data.connections.name"], _name));
        fields.Children.Add(_parts.Field(_texts["data.connections.provider"], _provider));
        _dsnField = _parts.Field(_texts["data.connections.dsn"], _dsn);
        fields.Children.Add(_dsnField);
        var source = new DockPanel { LastChildFill = true };
        _browse = _parts.Framed(_texts["data.connections.browse"], () => _ = AttemptAsync(BrowseAsync));
        _browse.Sized(Control.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        DockPanel.SetDock(_browse, Dock.Right);
        source.Children.Add(_browse);
        source.Children.Add(_connectionString);
        fields.Children.Add(_parts.Field(_texts["data.connections.string"], source));
        ShowDataSources();

        var credentials = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
        }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        var user = _parts.Field(_texts["data.connections.user"], _user);
        var password = _parts.Field(_texts["data.connections.password"], _password);

        Grid.SetColumn(user, 0);
        Grid.SetColumn(password, 1);

        credentials.Children.Add(user);
        credentials.Children.Add(password);

        _credentials = credentials;
        fields.Children.Add(credentials);
        ShowProviderFields();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        actions.Children.Add(_parts.Accented(_texts["data.connections.save"], () => _ = AttemptAsync(SaveAsync)));
        _test = _parts.Framed(_texts["data.connections.test"], () => _ = AttemptAsync(TestAsync));
        actions.Children.Add(_test);
        actions.Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));

        settings.Children.Add(_caption);
        settings.Children.Add(fields);

        var layout = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Bottom);
        layout.Children.Add(actions);
        layout.Children.Add(new ScrollViewer { Content = settings });

        return layout;
    }

    private ConnectionDescriptor? Selected() =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _connections.All.Count
            ? _connections.All[_list.SelectedIndex]
            : null;

    private void Edit(ConnectionDescriptor? connection)
    {
        _editing = connection?.Id;
        _caption.Text = connection?.DisplayName ?? _texts["data.connections.newTitle"];
        _name.Text = connection?.DisplayName ?? string.Empty;
        _connectionString.Text = connection?.ConnectionString ?? string.Empty;
        _user.Text = connection?.UserName ?? string.Empty;
        _password.Text = string.Empty;
        _outcome.Text = connection is null ? string.Empty : _texts["data.connections.secretkept"];

        if (connection is not null)
        {
            var index = _kinds.ToList().IndexOf(connection.Provider);
            if (index >= 0) _provider.SelectedIndex = index;
        }
    }

    private void Reload()
    {
        _list.ItemsSource = _connections.All.Select(connection => _parts.ListRow("ledger.data.provider", connection.DisplayName, _providerNames.Of(connection.Provider))).ToList();

        if (_connections.All.Count == 0) _outcome.Text = _texts["data.connections.none"];
        if (_kinds.Count == 0) _outcome.Text = _texts["data.connections.noprovider"];
    }

    private DatabaseProviderKind? Kind() =>
        _provider.SelectedIndex >= 0 && _provider.SelectedIndex < _kinds.Count ? _kinds[_provider.SelectedIndex] : null;

    private ConnectionDescriptor Drafted(string id, string name) => new()
    {
        Id = id,
        DisplayName = name,
        Provider = _kinds[_provider.SelectedIndex],
        ConnectionString = _connectionString.Text ?? string.Empty,
        UserName = _user.Text is { Length: > 0 } user && _traits.UsesCredentials(_kinds[_provider.SelectedIndex]) ? user : null,
        CredentialKey = _connections.Find(id)?.CredentialKey,
    };

    private async Task SaveAsync()
    {
        if (!IsNamed(out var name) || _provider.SelectedIndex < 0) return;

        var id = _editing ?? _ids.NewId(name, _connections.All.Select(known => known.Id));
        var typed = _traits.UsesCredentials(_kinds[_provider.SelectedIndex]) ? _password.Text : null;
        var secured = typed is { Length: > 0 } || _connections.Find(id)?.CredentialKey is not null;

        var secretKept = await _connections.SaveAsync(Drafted(id, name), typed).ConfigureAwait(true);

        _editing = id;
        _password.Text = string.Empty;
        _caption.Text = name;

        Reload();

        _list.SelectedIndex = _connections.All.ToList().FindIndex(known => known.Id == id);

        _outcome.Text = !secretKept ? _texts["data.connections.saved.refused"]
            : !secured ? _texts["data.connections.saved.plain"]
            : _texts["data.connections.saved"];
    }

    private void ShowProviderFields()
    {
        var kind = Kind();
        if (_credentials is not null) _credentials.IsVisible = kind is not { } chosen || _traits.UsesCredentials(chosen);
        if (_browse is not null) _browse.IsVisible = _files is not null && kind is { } file && _traits.FileExtensions(file).Count > 0;
    }

    private async Task BrowseAsync()
    {
        if (_files is null || Kind() is not { } kind) return;
        var extensions = _traits.FileExtensions(kind);
        if (extensions.Count == 0) return;
        await using var chosen = await _files.OpenFileAsync(_texts["data.connections.browse.title"],
            [new PulseOffice.Platform.FileFilter(_providerNames.Of(kind), extensions)]).ConfigureAwait(true);
        if (chosen is null) return;
        _connectionString.Text = _traits.FileConnectionString(kind, chosen.Path);
        if (string.IsNullOrWhiteSpace(_name.Text)) _name.Text = System.IO.Path.GetFileNameWithoutExtension(chosen.Path);
    }

    private void ShowDataSources()
    {
        if (_dsnField is null) return;
        var odbc = _provider.SelectedIndex >= 0 && _provider.SelectedIndex < _kinds.Count && _kinds[_provider.SelectedIndex] == DatabaseProviderKind.Odbc;
        var names = odbc && _dataSources is not null ? _dataSources.List().Select(source => source.Name).ToList() : [];
        _dsn.ItemsSource = names;
        _dsnField.IsVisible = names.Count > 0;
    }

    private void AskRemoval(ConnectionDescriptor? connection)
    {
        _removing = connection?.Id;
        _removal.IsVisible = connection is not null;
        if (connection is not null)
            _removalQuestion.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, _texts["data.connections.remove.confirm"], connection.DisplayName);
    }

    private async Task RemoveAsync()
    {
        if (_removing is not { } id || Selected()?.Id != id) return;
        AskRemoval(null);

        await _connections.RemoveAsync(id).ConfigureAwait(true);

        Edit(null);
        Reload();
    }

    private async Task TestAsync()
    {
        if (!IsNamed(out var name) || _provider.SelectedIndex < 0) return;

        var id = _editing ?? _ids.NewId(name, _connections.All.Select(known => known.Id));
        var draft = Drafted(id, name);
        if (_traits.UsesCredentials(draft.Provider) && _password.Text is { Length: > 0 } typed) draft = draft with { InsecureSecret = typed };
        var editing = _editing;

        _outcome.Text = _texts["data.connections.testing"];

        var provider = _providers.Get(draft.Provider);
        var test = await RunTestAsync(() => provider.TestConnectionAsync(draft, CancellationToken.None)).ConfigureAwait(true);
        if (_editing != editing) return;

        if (!test.Reachable) _logger.LogWarning("Connection test for provider {Provider} failed: {Failure}", draft.Provider, test.Failure ?? "connection not open");
        _outcome.Text = test.Reachable
            ? _texts["data.connections.ok"]
            : test.Failure is { Length: > 0 } failure
                ? string.Format(System.Globalization.CultureInfo.CurrentCulture, _texts["data.connections.failedBecause"], failure)
                : _texts["data.connections.failed"];
    }

    private async Task<T> RunTestAsync<T>(Func<Task<T>> test)
    {
        if (_test is not null) _test.IsEnabled = false;
        try
        {
            return await Task.Run(test).ConfigureAwait(true);
        }
        finally
        {
            if (_test is not null) _test.IsEnabled = true;
        }
    }

    private bool IsNamed(out string name)
    {
        name = _name.Text?.Trim() ?? string.Empty;
        if (name.Length > 0) return true;
        _outcome.Text = _texts["data.connections.nameNeeded"];
        _name.Focus();
        return false;
    }

    private async Task AttemptAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException and not OperationCanceledException)
        {
            _outcome.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, _texts["data.connections.error"], failure.Message);
        }
    }
}
