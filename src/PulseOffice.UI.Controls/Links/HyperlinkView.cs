using PulseOffice.Foundation.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Links;

public sealed record HyperlinkServices(ILinkAddresses Addresses, ITextCatalog Texts, IIconCatalog? Icons, Func<CancellationToken, Task<string?>>? BrowseFile);

public sealed class HyperlinkView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private readonly SearchFolding _folding = new();

    private readonly LinkRequest _request;
    private readonly HyperlinkServices _services;
    private readonly ITextCatalog _texts;
    private readonly ExclusiveChoices _kinds = new();
    private readonly Dictionary<LinkKind, Control> _pages = [];
    private readonly TextBox? _text;
    private readonly TextBox? _tip;
    private readonly TextBox _web;
    private readonly TextBox _file;
    private readonly TextBox _mailTo;
    private readonly TextBox _mailSubject;
    private readonly TextBox _newDocument;
    private readonly ComboBox? _frame;
    private readonly IReadOnlyList<string?> _frames = [null, "_self", "_blank"];
    private readonly TextBox _search;
    private readonly TreeView _places;
    private readonly TextBlock _placesEmpty;
    private readonly TextBox _reference;
    private readonly StackPanel _referenceRow;
    private readonly TextBlock _target;
    private readonly DialogFooter _footer;
    private readonly Button _confirm;
    private bool _textTouched;
    private bool _seeding;

    public event EventHandler<object?>? Completed;

    public HyperlinkView(LinkRequest request, HyperlinkServices services)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(services);
        _request = request;
        _services = services;
        _texts = services.Texts;
        var addresses = services.Addresses;
        var initialKind = addresses.Classify(request.Address, request.Places);
        if (!request.OfferedKinds.Contains(initialKind)) initialKind = request.OfferedKinds[0];

        _web = new TextBox { PlaceholderText = "https://", Text = initialKind == LinkKind.Web ? request.Address : string.Empty }.HoldsCode();
        _file = new TextBox { PlaceholderText = _texts["link.file.placeholder"], Text = initialKind == LinkKind.File ? addresses.ReadFile(request.Address) : string.Empty }.HoldsCode();
        var mail = initialKind == LinkKind.Mail ? addresses.ReadMail(request.Address) : new MailAddress(string.Empty, string.Empty);
        _mailTo = new TextBox { PlaceholderText = _texts["link.mail.placeholder"], Text = mail.To }.HoldsCode();
        _mailSubject = new TextBox { Text = mail.Subject };
        _newDocument = new TextBox { IsReadOnly = true, PlaceholderText = _texts["link.newDocument.placeholder"] };
        AutomationProperties.SetName(_newDocument, _texts["link.newDocument.path"]);
        _search = new TextBox { PlaceholderText = _texts["link.place.search"], Classes = { "search" } };
        _places = new TreeView
        {
            MinHeight = 200,
            MaxHeight = 260,
            ItemTemplate = new FuncTreeDataTemplate<LinkPlace>((place, _) => PlaceRow(place), place => place.Children),
        };
        _places.Styles.Add(new Style(selector => selector.OfType<TreeViewItem>())
        {
            Setters = { new Setter(TreeViewItem.IsExpandedProperty, true) },
        });
        _placesEmpty = new TextBlock { Text = _texts["link.place.none"], TextWrapping = TextWrapping.Wrap, IsVisible = false, MinHeight = 200 }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _reference = new TextBox { Text = "A1" }.HoldsCode();
        AutomationProperties.SetName(_reference, _texts["link.place.reference"]);
        _referenceRow = new StackPanel { IsVisible = false, Children = { new TextBlock { Text = _texts["link.place.reference"] }.Sized(TextBlock.FontSizeProperty, m => m.FontSize), _reference } }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        AutomationProperties.SetName(_places, _texts["link.place.tree"]);
        AutomationProperties.SetName(_search, _texts["link.place.search"]);
        ShowPlaces(string.Empty);
        if (initialKind == LinkKind.Place && addresses.FindPlace(request.Address, request.Places) is { } current) _places.SelectedItem = current;
        else if (initialKind == LinkKind.Place && ReferencedPlace(request.Places, request.Address) is { } referenced)
        {
            _places.SelectedItem = referenced;
            _reference.Text = request.Address[referenced.ReferenceBase!.Length..];
        }

        _textTouched = request.Text is { Length: > 0 } || !request.TextEditable;
        if (request.ShowsText)
        {
            _text = new TextBox { Text = request.Text ?? string.Empty, IsReadOnly = !request.TextEditable };
            AutomationProperties.SetName(_text, _texts["link.text"]);
        }

        if (request.ShowsTip)
        {
            _tip = new TextBox { Text = request.Tip ?? string.Empty, PlaceholderText = _texts["link.tip.placeholder"] };
            AutomationProperties.SetName(_tip, _texts["link.tip"]);
        }

        if (request.ShowsFrame)
        {
            _frame = new ComboBox
            {
                ItemsSource = new[] { _texts["link.frame.default"], _texts["link.frame.self"], _texts["link.frame.blank"] },
                SelectedIndex = Math.Max(0, _frames.ToList().IndexOf(request.Frame)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(_frame, _texts["link.frame"]);
        }

        _target = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var rail = new StackPanel { Spacing = 2 }.Sized(StackPanel.WidthProperty, m => m.Scaled(154));
        foreach (var kind in request.OfferedKinds)
        {
            var tile = KindTile(kind);
            _kinds.Add(tile, _texts["link.kind." + KeyOf(kind)]);
            rail.Children.Add(tile);
        }
        AutomationProperties.SetName(rail, _texts["link.kind"]);

        _pages[LinkKind.Web] = WebPage();
        _pages[LinkKind.Place] = PlacePage();
        _pages[LinkKind.File] = FilePage();
        _pages[LinkKind.Mail] = MailPage();
        _pages[LinkKind.NewDocument] = NewDocumentPage();

        var pageHost = new Panel();
        foreach (var kind in request.OfferedKinds) pageHost.Children.Add(_pages[kind]);

        var right = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        Grid.SetIsSharedSizeScope(right, true);
        if (_text is not null)
        {
            var textSection = new DialogSection(null);
            textSection.Add(_texts["link.text"], _text, editorWidth: 320);
            if (_tip is not null) textSection.Add(_texts["link.tip"], _tip, editorWidth: 320);
            right.Children.Add(textSection);
        }
        else if (_tip is not null)
        {
            var tipSection = new DialogSection(null);
            tipSection.Add(_texts["link.tip"], _tip, editorWidth: 320);
            right.Children.Add(tipSection);
        }
        right.Children.Add(pageHost);
        if (_frame is not null)
        {
            var frameSection = new DialogSection(null);
            frameSection.Add(_texts["link.frame"], _frame, editorWidth: 320);
            right.Children.Add(frameSection);
        }
        right.Children.Add(_target);

        var railFrame = new Border
        {
            Padding = new Thickness(4),
            BorderThickness = new Thickness(1),
            Child = rail,
            VerticalAlignment = VerticalAlignment.Stretch,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight + 2)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
         .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        Grid.SetColumn(right, 1);
        body.Children.Add(railFrame);
        body.Children.Add(right);

        _footer = new DialogFooter();
        if (request.CanRemove)
            _footer.WithAction(_texts["link.remove"], () => Completed?.Invoke(this, new LinkChoice(LinkKind.Web, string.Empty, string.Empty) { Remove = true }));
        _footer.WithCancel(_texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(_texts["prompt.confirm"], Confirm, out _confirm, primary: true);

        _kinds.Changed += (_, _) => ShowKind();
        _kinds.Select(request.OfferedKinds.ToList().IndexOf(initialKind), notify: false);
        ShowKind();

        foreach (var box in new[] { _web, _file, _mailTo, _mailSubject, _newDocument }) box.TextChanged += (_, _) => Refresh();
        _search.TextChanged += (_, _) =>
        {
            ShowPlaces(_search.Text ?? string.Empty);
            Refresh();
        };
        _places.SelectionChanged += (_, _) => Refresh();
        _reference.TextChanged += (_, _) => Refresh();
        _places.DoubleTapped += (_, _) =>
        {
            if (_confirm.IsEnabled) Confirm();
        };
        _search.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Down) return;
            if (_places.ItemCount > 0)
            {
                _places.SelectedItem ??= FirstSelectable(_places.ItemsSource as IEnumerable<LinkPlace> ?? []);
                _places.Focus(NavigationMethod.Directional);
            }
            e.Handled = true;
        };
        if (_text is not null)
        {
            _text.TextChanged += (_, _) =>
            {
                if (!_seeding) _textTouched = true;
            };
        }
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && _confirm.IsEnabled)
            {
                Confirm();
                e.Handled = true;
            }
        };

        Loaded += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusPage(), Avalonia.Threading.DispatcherPriority.Input);

        Refresh();
        Content = body;
    }

    public Control? Footer => _footer;

    public double? PreferredWidth => 640;

    public LinkKind Kind => _request.OfferedKinds[Math.Max(0, _kinds.Selected)];

    public IReadOnlyList<ToggleButton> KindTiles => _kinds.Items;

    public TextBox? TextBox => _text;

    public TextBox? TipBox => _tip;

    public TextBox WebBox => _web;

    public TextBox FileBox => _file;

    public TextBox MailToBox => _mailTo;

    public TextBox MailSubjectBox => _mailSubject;

    public TextBox SearchBox => _search;

    public TreeView Places => _places;

    public Button ConfirmButton => _confirm;

    public TextBox NewDocumentBox => _newDocument;

    public ComboBox? FrameBox => _frame;

    public string Address => Kind switch
    {
        LinkKind.Web => _services.Addresses.Web(_web.Text ?? string.Empty),
        LinkKind.File => _services.Addresses.File(_file.Text ?? string.Empty),
        LinkKind.NewDocument => _newDocument.Text is { Length: > 0 } created ? _services.Addresses.File(created) : string.Empty,
        LinkKind.Mail => _services.Addresses.Mail(new MailAddress(_mailTo.Text ?? string.Empty, _mailSubject.Text ?? string.Empty)),
        _ => PlaceAddress(),
    };

    public TextBox ReferenceBox => _reference;

    private string PlaceAddress()
    {
        if (!ShowsPlaces()) return TypedAddress();
        if (_places.SelectedItem is LinkPlace { Selectable: true } place)
            return place.ReferenceBase is null || _request.AcceptsReference(_reference.Text ?? string.Empty)
                ? place.AddressFor(_reference.Text ?? string.Empty)
                : string.Empty;
        return string.Empty;
    }

    private bool ShowsPlaces() => Filter(_request.Places, _folding.Query(_search.Text)).Count > 0;

    private string TypedAddress() =>
        _request.TypedPlace((_search.Text ?? string.Empty).Trim()) is { } typed ? typed.Place.AddressFor(typed.Reference) : string.Empty;

    private LinkPlace? ReferencedPlace(IReadOnlyList<LinkPlace> places, string address)
    {
        foreach (var place in places)
        {
            if (place is { Selectable: true, ReferenceBase: { } prefix } && address.StartsWith(prefix, StringComparison.Ordinal)
                && _request.AcceptsReference(address[prefix.Length..])) return place;
            if (ReferencedPlace(place.Children, address) is { } nested) return nested;
        }
        return null;
    }

    public void SelectKind(LinkKind kind)
    {
        var index = _request.OfferedKinds.ToList().IndexOf(kind);
        if (index >= 0) _kinds.Select(index, notify: true);
    }

    public LinkChoice? Result()
    {
        var address = Address;
        if (!_services.Addresses.IsComplete(Kind, address)) return null;
        var shown = _text?.Text is { Length: > 0 } typed ? typed : Fallback(address);
        return new LinkChoice(Kind, address, shown) { Tip = _tip?.Text is { Length: > 0 } tip ? tip.Trim() : null, Frame = _frame is null ? null : _frames[Math.Max(0, _frame.SelectedIndex)] };
    }

    private string Fallback(string address) => Kind switch
    {
        LinkKind.Place => ShowsPlaces() && _places.SelectedItem is LinkPlace place
            ? place.ReferenceBase is null ? place.Label.Trim() : $"{place.Label.Trim()}!{(_reference.Text ?? string.Empty).Trim()}"
            : (_search.Text ?? address).Trim(),
        LinkKind.Mail => _services.Addresses.ReadMail(address).To,
        LinkKind.File or LinkKind.NewDocument => Path.GetFileName(_services.Addresses.ReadFile(address)) is { Length: > 0 } name ? name : address,
        _ => address,
    };

    private void Confirm()
    {
        if (Result() is { } choice) Completed?.Invoke(this, choice);
    }

    private void ShowKind()
    {
        foreach (var (kind, page) in _pages) page.IsVisible = kind == Kind;
        Refresh();
    }

    private void FocusPage()
    {
        Control target = Kind switch
        {
            LinkKind.Web => _web,
            LinkKind.File => _file,
            LinkKind.Mail => _mailTo,
            LinkKind.NewDocument => _newDocument,
            _ => _search,
        };
        target.Focus(NavigationMethod.Tab);
    }

    private void Refresh()
    {
        _referenceRow.IsVisible = _places.SelectedItem is LinkPlace { ReferenceBase: not null };
        var address = Address;
        var complete = _services.Addresses.IsComplete(Kind, address);
        _confirm.IsEnabled = complete;
        _target.Text = complete ? _texts.Format("link.target", Kind == LinkKind.Place ? Fallback(address) : address) : _texts["link.target.missing"];
        if (_text is null || _textTouched) return;
        _seeding = true;
        _text.Text = complete ? Fallback(address) : string.Empty;
        _seeding = false;
    }

    private void ShowPlaces(string filter)
    {
        var shown = Filter(_request.Places, _folding.Query(filter));
        _places.ItemsSource = shown;
        _placesEmpty.IsVisible = shown.Count == 0;
        _places.IsVisible = shown.Count > 0;
        _placesEmpty.Text = shown.Count == 0 && TypedAddress().Length > 0 ? _texts.Format("link.place.typed", filter.Trim()) : _texts["link.place.none"];
    }

    private IReadOnlyList<LinkPlace> Filter(IReadOnlyList<LinkPlace> places, ISearchQuery filter)
    {
        if (filter.IsEmpty) return places;
        var kept = new List<LinkPlace>();
        foreach (var place in places)
        {
            var children = Filter(place.Children, filter);
            if (filter.Finds(place.Label)) kept.Add(place);
            else if (children.Count > 0) kept.Add(place with { Children = children });
        }
        return kept;
    }

    private LinkPlace? FirstSelectable(IEnumerable<LinkPlace> places)
    {
        foreach (var place in places)
        {
            if (place.Selectable) return place;
            if (FirstSelectable(place.Children) is { } nested) return nested;
        }
        return null;
    }

    private Control PlaceRow(LinkPlace place)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (_services.Icons?.Find(place.Icon) is { } geometry)
            row.Children.Add(new IconView(geometry, m => m.IconSize - 2).Themed(IconView.ForegroundProperty, place.Selectable ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary));
        var label = new TextBlock { Text = place.Label.Trim(), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(360)).Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        if (!place.Selectable) label.FontWeight = FontWeight.SemiBold;
        row.Children.Add(label);
        AutomationProperties.SetName(row, place.Label.Trim());
        return row;
    }

    private ToggleButton KindTile(LinkKind kind)
    {
        var face = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        if (_services.Icons?.Find("link.kind." + KeyOf(kind)) is { } geometry)
            face.Children.Add(new IconView(geometry, m => m.IconSize + 4).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary));
        face.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = _texts["link.kind." + KeyOf(kind)], FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(100)).Sized(TextBlock.FontSizeProperty, m => m.FontSize),
                new TextBlock { Text = _texts["link.kind." + KeyOf(kind) + ".hint"], TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(100)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
            },
        });
        var tile = new ToggleButton
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            BorderThickness = new Thickness(0),
            Content = face,
        }
            .Sized(ToggleButton.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall))
            .Sized(ToggleButton.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        tile.Classes.Add("iconChoice");
        return tile;
    }

    private Control WebPage()
    {
        var section = new DialogSection(_texts["link.kind.web"]);
        section.Add(_texts["link.web.address"], _web, editorWidth: 320);
        section.Add(null, Hint(_texts["link.web.hint"]), DialogRowKind.Indented, editorWidth: 320);
        return section;
    }

    private Control PlacePage()
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        stack.Children.Add(new TextBlock { Text = _texts["link.place.explanation"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        stack.Children.Add(_search);
        var frame = new Border
        {
            BorderThickness = new Thickness(1),
            Child = new Panel { Children = { _places, _placesEmpty } },
            Padding = new Thickness(2),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BorderBrushProperty, Palette.Keys.FieldBorder)
         .Themed(Border.BackgroundProperty, Palette.Keys.Surface);
        stack.Children.Add(frame);
        stack.Children.Add(_referenceRow);
        return stack;
    }

    private Control FilePage()
    {
        var section = new DialogSection(_texts["link.kind.file"]);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        row.Children.Add(_file);
        if (_services.BrowseFile is { } browse)
        {
            var button = new Button { Content = _texts["form.browse"], VerticalAlignment = VerticalAlignment.Stretch };
            button.Click += async (_, _) =>
            {
                button.IsEnabled = false;
                try
                {
                    if (await browse(CancellationToken.None).ConfigureAwait(true) is { Length: > 0 } chosen) _file.Text = chosen;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or OperationCanceledException)
                {
                }
                finally
                {
                    button.IsEnabled = true;
                }
            };
            Grid.SetColumn(button, 1);
            row.Children.Add(button);
        }
        section.Add(_texts["link.file.path"], row, editorWidth: 340);
        section.Add(null, Hint(_texts["link.file.hint"]), DialogRowKind.Indented, editorWidth: 320);
        return section;
    }

    private Control MailPage()
    {
        var section = new DialogSection(_texts["link.kind.mail"]);
        section.Add(_texts["link.mail.to"], _mailTo, editorWidth: 320);
        section.Add(_texts["link.mail.subject"], _mailSubject, editorWidth: 320);
        return section;
    }

    private Control NewDocumentPage()
    {
        var section = new DialogSection(_texts["link.kind.newDocument"]);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        row.Children.Add(_newDocument);
        if (_request.CreateDocument is { } create)
        {
            var button = new Button { Content = _texts["link.newDocument.create"], VerticalAlignment = VerticalAlignment.Stretch };
            button.Click += async (_, _) =>
            {
                button.IsEnabled = false;
                try
                {
                    if (await create(CancellationToken.None).ConfigureAwait(true) is { Length: > 0 } created) _newDocument.Text = created;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or OperationCanceledException)
                {
                }
                finally
                {
                    button.IsEnabled = true;
                }
            };
            Grid.SetColumn(button, 1);
            row.Children.Add(button);
        }
        section.Add(_texts["link.newDocument.path"], row, editorWidth: 340);
        section.Add(null, Hint(_texts["link.newDocument.hint"]), DialogRowKind.Indented, editorWidth: 320);
        return section;
    }

    private static TextBlock Hint(string text) =>
        new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private static string KeyOf(LinkKind kind) => kind switch
    {
        LinkKind.Web => "web",
        LinkKind.Place => "place",
        LinkKind.File => "file",
        LinkKind.NewDocument => "newDocument",
        _ => "mail",
    };
}
