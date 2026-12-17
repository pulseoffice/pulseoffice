using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Remote.UI;

public sealed class RemoteArchiveList : UserControl
{
    private readonly ITextCatalog _texts;
    private readonly IIconCatalog? _icons;
    private readonly IRemoteSignIn? _signIn;
    private readonly DesignTokens.Metrics _metrics;
    private readonly ListBox _list = new();
    private IReadOnlyList<RemoteConnection> _shown = [];
    private readonly List<Action> _reveals = [];

    public RemoteArchiveList(ITextCatalog texts, DesignTokens.Metrics metrics, IIconCatalog? icons, IRemoteSignIn? signIn)
    {
        _texts = texts;
        _metrics = metrics;
        _icons = icons;
        _signIn = signIn;

        var parts = new DialogParts(metrics, icons);
        var add = parts.Quiet(string.Empty, "ui.add", () => AddRequested?.Invoke(this, EventArgs.Empty));
        ToolTip.SetTip(add, texts["remote.addArchive"]);
        AutomationProperties.SetName(add, texts["remote.addArchive"]);
        AddButton = add;

        var caption = parts.Caption(texts["remote.archives"]);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.Margin = default;

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, metrics.SpacingSmall / 2) };
        DockPanel.SetDock(add, Dock.Right);
        header.Children.Add(add);
        header.Children.Add(caption);

        _list.Classes.Add("compact");
        _list.Background = Brushes.Transparent;
        _list.BorderThickness = default;
        AutomationProperties.SetName(_list, texts["remote.archives"]);
        _list.SelectionChanged += (_, _) =>
        {
            foreach (var reveal in _reveals) reveal();
            Chosen?.Invoke(this, EventArgs.Empty);
        };
        _list.DoubleTapped += (_, _) => Request(EditRequested);
        _list.KeyDown += (_, args) =>
        {
            if (args.Key == Key.F2) Request(EditRequested);
            else if (args.Key == Key.Delete) Request(DeleteRequested);
            else return;
            args.Handled = true;
        };

        var frame = new Border
        {
            Child = _list,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(metrics.RadiusTight),
        };
        frame.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        frame.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(frame);
        Content = layout;
    }

    public event EventHandler? Chosen;

    public event EventHandler? AddRequested;

    public event EventHandler<RemoteConnection>? EditRequested;

    public event EventHandler<RemoteConnection>? DeleteRequested;

    public Button AddButton { get; }

    public ListBox List => _list;

    public RemoteConnection? Current =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _shown.Count ? _shown[_list.SelectedIndex] : null;

    public void Show(IReadOnlyList<RemoteConnection> connections, string? select)
    {
        _shown = connections;
        _reveals.Clear();
        _list.ItemsSource = connections.Select(Row).ToList();
        if (connections.Count == 0) return;
        _list.SelectedIndex = Math.Max(0, connections.ToList().FindIndex(known => known.Name == select));
    }

    public void Select(int index) => _list.SelectedIndex = index;

    public string Status(RemoteConnection connection) => connection.Protocol switch
    {
        { } protocol when protocol.NeedsSignIn() && _signIn is not null => _signIn.IsSignedIn(connection)
            ? _texts.Format("remote.status.signedIn", _texts[$"remote.protocol.{protocol}"])
            : _texts.Format("remote.status.signedOut", _texts[$"remote.protocol.{protocol}"]),
        RemoteProtocol.WebDav when Uri.TryCreate(connection.Url, UriKind.Absolute, out var address) && address.Host.Length > 0
            => $"{_texts["remote.protocol.WebDav"]} · {address.Host}",
        { } protocol => _texts[$"remote.protocol.{protocol}"],
    };

    public static string IconOf(RemoteProtocol protocol) => protocol == RemoteProtocol.WebDav ? "ui.server" : "ui.cloud";

    private void Request(EventHandler<RemoteConnection>? handler)
    {
        if (Current is { } connection) handler?.Invoke(this, connection);
    }

    private Control Row(RemoteConnection connection)
    {
        var parts = new DialogParts(_metrics, _icons);

        var edit = parts.Quiet(string.Empty, "ledger.shape.edit", () => EditRequested?.Invoke(this, connection));
        var delete = parts.Quiet(string.Empty, "ui.delete", () => DeleteRequested?.Invoke(this, connection));
        foreach (var (button, key) in new[] { (edit, "remote.editNamed"), (delete, "remote.deleteNamed") })
        {
            button.Focusable = false;
            button.Padding = new Thickness(3);
            ToolTip.SetTip(button, _texts.Format(key, connection.Name));
            AutomationProperties.SetName(button, _texts.Format(key, connection.Name));
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Opacity = 0, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(edit);
        actions.Children.Add(delete);

        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock { Text = connection.Name, FontSize = _metrics.FontSize, TextTrimming = TextTrimming.CharacterEllipsis });
        names.Children.Add(new TextBlock
        {
            Text = Status(connection),
            FontSize = Math.Max(9, _metrics.FontSizeSmall),
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = _metrics.SpacingSmall,
            Background = Brushes.Transparent,
            Tag = connection,
        };

        if (_icons?.Find(IconOf(connection.Protocol)) is { } geometry)
            row.Children.Add(new IconView(geometry, _metrics.IconSize + 2) { VerticalAlignment = VerticalAlignment.Center });

        Grid.SetColumn(names, 1);
        Grid.SetColumn(actions, 2);
        row.Children.Add(names);
        row.Children.Add(actions);

        void Reveal() => actions.Opacity = row.IsPointerOver || ReferenceEquals(Current, connection) ? 1 : 0;
        row.PointerEntered += (_, _) => Reveal();
        row.PointerExited += (_, _) => Reveal();
        _reveals.Add(Reveal);

        row.ContextMenu = new ContextMenu
        {
            ItemsSource = new[]
            {
                Item(_texts["remote.edit"], () => EditRequested?.Invoke(this, connection)),
                Item(_texts["remote.delete"], () => DeleteRequested?.Invoke(this, connection)),
            },
        };

        AutomationProperties.SetName(row, $"{connection.Name}, {Status(connection)}");
        return row;
    }

    private static MenuItem Item(string header, Action run)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => run();
        return item;
    }
}
