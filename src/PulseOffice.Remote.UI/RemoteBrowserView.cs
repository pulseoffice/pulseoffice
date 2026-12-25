using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Remote.UI;

public sealed record RemoteChoice(RemoteConnection Connection, string Path);

public sealed class RemoteBrowserView : UserControl, IDialogContent, IDialogFooterOwner
{
    private static readonly RemoteProtocol[] Protocols =
    [
        RemoteProtocol.WebDav, RemoteProtocol.OneDrive, RemoteProtocol.GoogleDrive,
        RemoteProtocol.Dropbox, RemoteProtocol.ICloudDrive,
    ];

    private readonly IRemoteConnectionDirectory _connections;
    private readonly IRemoteStorageProvider _storages;
    private readonly IRemoteSignIn? _signIn;
    private readonly IRemoteCredentials _credentials;
    private readonly IRemoteFileNames _fileNames;
    private readonly IIconCatalog _icons;
    private readonly ITextCatalog _texts;
    private readonly IDiagnosticTexts _diagnostics;
    private readonly IDialogParts _parts;
    private readonly bool _saving;

    private readonly RemoteArchiveList _archives;
    private readonly RemoteFolderPane _folder;
    private readonly ListStateView _welcome;
    private readonly TextBox _name = new();
    private readonly TextBlock _outcome = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _warning = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly Button _undo;
    private readonly Panel _right = new();
    private readonly Grid _layout = new();

    private readonly ComboBox _protocol = new();
    private readonly TextBox _url = new TextBox().HoldsCode();
    private readonly TextBox _user = new();
    private readonly TextBox _password = new() { PasswordChar = '•' };
    private readonly TextBox _title = new();

    private Control? _browser;
    private Control? _editor;
    private Button? _forgetButton;
    private Button? _primary;
    private readonly TextBlock _editorCaption = new();

    private string? _editing;
    private bool _reloading;
    private (RemoteConnection Connection, string? Password)? _removed;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; private set; }

    public RemoteArchiveList Archives => _archives;

    public RemoteFolderPane Folder => _folder;

    public ListStateView Welcome => _welcome;

    public Button PrimaryButton => _primary!;

    public bool IsEditing => _editing is not null;

    public RemoteBrowserView(
        IRemoteConnectionDirectory connections,
        IRemoteStorageProvider storages,
        IRemoteCredentials credentials,
        IRemoteFileNames fileNames,
        ITextCatalog texts,
        IDiagnosticTexts diagnostics,
        bool saving,
        IIconCatalog icons,
        string? suggestedName = null,
        IRemoteSignIn? signIn = null)
    {
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _storages = storages ?? throw new ArgumentNullException(nameof(storages));
        _credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
        _fileNames = fileNames ?? throw new ArgumentNullException(nameof(fileNames));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _signIn = signIn;
        _parts = new DialogParts(icons);
        _saving = saving;
        _name.Text = suggestedName ?? string.Empty;

        _archives = new RemoteArchiveList(texts, icons, signIn);
        _folder = new RemoteFolderPane(storages, texts, diagnostics, icons);
        _welcome = new ListStateView(icons);
        _undo = _parts.Quiet(texts["remote.undo"], null, Undo);

        Content = Build();

        Reload(null);
    }

    private Control Build()
    {
        Footer = new DialogFooter()
            .WithCancel(_texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(_texts[_saving ? "remote.saveAction" : "remote.openAction"], Confirm, out var primary, primary: true);
        _primary = primary;

        _layout.SizedColumns("220,*");
        _layout.RowDefinitions = new RowDefinitions("*,Auto");
        _layout.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        _layout.Sized(Grid.HeightProperty, m => 420 * m.DialogScale);
        _layout.Sized(Avalonia.Layout.Layoutable.MinWidthProperty, m => m.Scaled(640));

        Grid.SetColumn(_archives, 0);
        Grid.SetRowSpan(_archives, 2);
        Grid.SetColumn(_right, 1);

        _outcome.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _outcome.VerticalAlignment = VerticalAlignment.Center;
        _outcome.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _warning.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _warning.Themed(TextBlock.ForegroundProperty, Palette.Keys.Warning);

        _undo.IsVisible = false;
        var note = new StackPanel { Orientation = Orientation.Horizontal, Children = { _outcome, _undo } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        var messages = new StackPanel { Children = { _warning, note } }.Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        Grid.SetColumn(messages, 1);
        Grid.SetRow(messages, 1);

        _layout.Children.Add(_archives);
        _layout.Children.Add(_right);
        _layout.Children.Add(messages);

        _archives.Chosen += (_, _) =>
        {
            if (!_reloading) Chosen();
        };
        _archives.AddRequested += (_, _) => StartNew();
        _archives.EditRequested += (_, connection) => Edit(connection);
        _archives.DeleteRequested += (_, connection) => _ = GuardedAsync(() => DeleteAsync(connection));

        _folder.SelectionChanged += (_, _) => Refresh();
        _folder.FileActivated += (_, _) => Confirm();
        _name.TextChanged += (_, _) => Refresh();

        _browser = Browser();
        _editor = Editor();

        return _layout;
    }

    private Control Browser()
    {
        if (!_saving) return _folder;

        var naming = _parts.Field(_texts["remote.name"], _name);
        naming.Sized(Control.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
        AutomationProperties.SetName(_name, _texts["remote.name"]);

        var layout = new DockPanel();
        DockPanel.SetDock(naming, Dock.Bottom);
        layout.Children.Add(naming);
        layout.Children.Add(_folder);
        return layout;
    }

    private Control Editor()
    {
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        var caption = _editorCaption;
        caption.Text = _texts["remote.newArchive.title"];
        caption.FontWeight = FontWeight.SemiBold;
        caption.Sized(TextBlock.FontSizeProperty, m => m.FontSize);

        _protocol.ItemsSource = Protocols.Select(protocol => _texts[$"remote.protocol.{protocol}"]).ToList();
        _protocol.SelectedIndex = 0;
        _protocol.SelectionChanged += (_, _) => ShowFieldsForProtocol();
        _protocol.HorizontalAlignment = HorizontalAlignment.Stretch;

        var fields = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        fields.Children.Add(_parts.Field(_texts["remote.archiveName"], _title));
        fields.Children.Add(_parts.Field(_texts["remote.protocol"], _protocol));
        fields.Children.Add(_parts.Field(_texts["remote.url"], _url));
        fields.Children.Add(_parts.Field(_texts["remote.user"], _user));
        fields.Children.Add(_parts.Field(_texts["remote.password"], _password));

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        _forgetButton = _parts.Quiet(_texts["remote.delete"], "ui.delete", ForgetConnection);

        buttons.Children.Add(_parts.Accented(_texts["remote.save"], SaveConnection));
        buttons.Children.Add(_forgetButton);
        buttons.Children.Add(_parts.Quiet(_texts["prompt.cancel"], null, ShowBrowser));

        layout.Children.Add(caption);
        layout.Children.Add(fields);
        layout.Children.Add(buttons);

        return layout;
    }

    private void ShowBrowser()
    {
        _editing = null;
        _right.Children.Clear();

        if (_connections.All.Count == 0)
        {
            _welcome.ShowEmpty("ui.cloud", _texts["remote.welcome.title"], _texts["remote.welcome.line"], _texts["remote.addArchive"], StartNew);
            _right.Children.Add(_welcome);
            Grid.SetColumn(_right, 0);
            Grid.SetColumnSpan(_right, 2);
            _archives.IsVisible = false;
        }
        else
        {
            Grid.SetColumn(_right, 1);
            Grid.SetColumnSpan(_right, 1);
            _archives.IsVisible = true;
            if (_browser is not null) _right.Children.Add(_browser);
        }

        Refresh();
    }

    private void ShowEditor()
    {
        Warn(string.Empty);
        _outcome.Text = string.Empty;
        _undo.IsVisible = false;
        var alone = _connections.All.Count == 0;
        Grid.SetColumn(_right, alone ? 0 : 1);
        Grid.SetColumnSpan(_right, alone ? 2 : 1);
        _archives.IsVisible = !alone;
        _right.Children.Clear();
        if (_editor is not null) _right.Children.Add(_editor);
        ShowFieldsForProtocol();
        Refresh();
        _title.Focus();
    }

    private void StartNew()
    {
        _editing = string.Empty;
        _editorCaption.Text = _texts["remote.newArchive.title"];
        _title.Text = string.Empty;
        _url.Text = string.Empty;
        _user.Text = string.Empty;
        _password.Text = string.Empty;
        _protocol.SelectedIndex = 0;
        if (_forgetButton is not null) _forgetButton.IsVisible = false;
        ShowEditor();
    }

    private void Edit(RemoteConnection connection)
    {
        _editing = connection.Name;
        _editorCaption.Text = _texts["remote.editArchive.title"];
        _title.Text = connection.Name;
        _url.Text = connection.Url;
        _user.Text = connection.User;
        _password.Text = string.Empty;
        _protocol.SelectedIndex = Math.Max(0, Array.IndexOf(Protocols, connection.Protocol));
        if (_forgetButton is not null) _forgetButton.IsVisible = true;
        ShowEditor();
    }

    private RemoteProtocol ChosenProtocol =>
        Protocols[Math.Clamp(_protocol.SelectedIndex, 0, Protocols.Length - 1)];

    private void ShowFieldsForProtocol()
    {
        if (_editor is not StackPanel layout) return;
        if (layout.Children[1] is not StackPanel fields) return;

        var addressed = ChosenProtocol.NeedsAddress();

        for (var index = 2; index < fields.Children.Count; index++)
            fields.Children[index].IsVisible = addressed;
    }

    private void Reload(string? select)
    {
        _reloading = true;
        _archives.Show(_connections.All, select);
        _reloading = false;
        ShowBrowser();
        if (_connections.All.Count > 0) Chosen();
    }

    private void Chosen()
    {
        if (_editing is not null) ShowBrowser();

        if (_archives.Current is not { } connection)
        {
            _folder.Clear(null);
            Refresh();
            return;
        }

        if (connection.Protocol.NeedsSignIn() && _signIn is not null && !_signIn.IsSignedIn(connection))
        {
            _folder.Clear(connection);
            _folder.State.ShowEmpty("ui.cloud", _texts.Format("remote.signInNeeded.title", connection.Name), _texts["remote.signInNeeded"], _texts["remote.signIn"], SignIn);
            Refresh();
            return;
        }

        _ = GuardedAsync(() => _folder.BrowseAsync(connection, "/"));
        Refresh();
    }

    private void Refresh()
    {
        if (_primary is null) return;
        _primary.IsEnabled = _editing is null && _archives.Current is not null && (_saving
            ? _name.Text is { Length: > 0 } && ReferenceEquals(_folder.Connection, _archives.Current)
            : _folder.Selected is { IsFolder: false });
    }

    private void SaveConnection() => _ = GuardedAsync(SaveConnectionAsync);

    private async Task SaveConnectionAsync()
    {
        var protocol = ChosenProtocol;
        var url = (_url.Text ?? string.Empty).Trim();

        if (protocol.NeedsAddress() && url.Length == 0)
        {
            Warn(_texts["remote.urlMissing"]);
            _url.Focus();
            return;
        }

        var name = _title.Text is { Length: > 0 } declared
            ? declared.Trim()
            : protocol.NeedsAddress()
                ? Uri.TryCreate(url, UriKind.Absolute, out var address) && address.Host.Length > 0 ? address.Host : url
                : _texts[$"remote.protocol.{protocol}"];

        var connection = new RemoteConnection
        {
            Name = name,
            Protocol = protocol,
            Url = url,
            User = protocol.NeedsAddress() ? _user.Text ?? string.Empty : string.Empty,
        };

        var renamed = _editing is { Length: > 0 } previous && previous != name ? _connections.Find(previous) : null;
        var secret = _password.Text is { Length: > 0 } typed
            ? typed
            : renamed is not null
                ? await _credentials.PasswordAsync(renamed).ConfigureAwait(true)
                : null;

        if (renamed is not null) _connections.Remove(renamed.Name);
        _connections.Save(connection);

        if (renamed is not null) await _credentials.ForgetAsync(renamed).ConfigureAwait(true);
        var lost = secret is { Length: > 0 } && !await _credentials.KeepPasswordAsync(connection, secret).ConfigureAwait(true);

        _editing = null;
        Reload(name);

        Note(lost ? string.Empty : _texts.Format(secret is { Length: > 0 } ? "remote.saved" : "remote.savedWithoutPassword", name));
        if (lost) Warn(_texts.Format("remote.passwordNotStored", name));
    }

    private void Warn(string message)
    {
        _warning.Text = message;
        _warning.IsVisible = message.Length > 0;
    }

    private void Note(string message, bool undoable = false)
    {
        _outcome.Text = message;
        _undo.IsVisible = undoable;
    }

    private void ForgetConnection()
    {
        if (_editing is { Length: > 0 } name && _connections.Find(name) is { } connection)
        {
            _ = GuardedAsync(() => DeleteAsync(connection));
            return;
        }

        _editing = null;
        Reload(_archives.Current?.Name);
    }

    private async Task DeleteAsync(RemoteConnection connection)
    {
        var password = await _credentials.PasswordAsync(connection).ConfigureAwait(true);
        _connections.Remove(connection.Name);
        await _credentials.ForgetAsync(connection).ConfigureAwait(true);
        _removed = (connection, password);
        _editing = null;
        Reload(null);
        Note(_texts.Format("remote.deleted", connection.Name), undoable: true);
        if (_connections.All.Count > 0) _archives.List.Focus();
        else _welcome.Action.Focus();
    }

    private void Undo()
    {
        if (_removed is not { } removed) return;
        _removed = null;
        _ = GuardedAsync(async () =>
        {
            _connections.Save(removed.Connection);
            if (removed.Password is { Length: > 0 } password)
                await _credentials.KeepPasswordAsync(removed.Connection, password).ConfigureAwait(true);
            Reload(removed.Connection.Name);
            Note(string.Empty);
        });
    }

    private void SignIn() => _ = GuardedAsync(SignInAsync);

    private async Task GuardedAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Warn(_texts.Format("remote.unexpected", ex.Message));
        }
    }

    private async Task SignInAsync()
    {
        if (_signIn is null || _archives.Current is not { } connection) return;

        _folder.State.ShowLoading(_texts["remote.signingIn"]);

        var outcome = await _signIn.SignInAsync(connection).ConfigureAwait(true);

        if (outcome.Succeeded)
        {
            Note(_texts.Format("remote.signedIn", connection.Name));
            Reload(connection.Name);
            if (outcome.Diagnostics.FirstOrDefault(item => item.Code == "CLOUD020") is not null)
                Warn(_texts.Format("remote.tokenNotStored", connection.Name));
            return;
        }

        _folder.State.ShowError(_texts["remote.signInFailed"], _diagnostics.Describe(outcome.Diagnostics[0]), _texts["remote.retry"], SignIn);
    }

    private void Confirm()
    {
        if (_editing is not null || _archives.Current is not { } connection) return;

        if (_saving)
        {
            if (_name.Text is not { Length: > 0 } name)
            {
                Warn(_texts["remote.nameMissing"]);
                return;
            }

            if (!_fileNames.IsValid(name))
            {
                Warn(_texts["remote.nameInvalid"]);
                return;
            }

            Completed?.Invoke(this, new RemoteChoice(connection, $"{_folder.Path.TrimEnd('/')}/{name}"));
            return;
        }

        if (_folder.Selected is not { IsFolder: false } file) return;

        Completed?.Invoke(this, new RemoteChoice(connection, file.Path));
    }
}
