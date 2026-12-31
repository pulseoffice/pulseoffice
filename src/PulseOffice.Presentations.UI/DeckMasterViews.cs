using PulseOffice.Document.Tables;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using System;
using System.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckMasterViews(DeckViewState state, IDeckViewHost host, ISlideRenderer renderer, IHandoutLayout handoutLayout, ISlideFactory masterSlides, IDeckChoiceNames names, Design.ILayoutChoices layouts)
{
    private readonly DeckViewState _state = state;
    private readonly IDeckViewHost _host = host;
    private readonly Presentation _deck = state.Deck;
    private readonly DeckActions _actions = state.Actions;
    private readonly ITextCatalog _texts = state.Texts;
    private readonly ISlideRenderer _renderer = renderer;
    private readonly IHandoutLayout _handoutLayout = handoutLayout;
    private readonly ISlideFactory _masterSlides = masterSlides;

    private readonly Design.ILayoutChoices _layouts = layouts;

    private readonly DeckMasterLayoutTools _tools = new(state, host);

    private SlideMaster EditedMaster()
    {
        var master = _deck.MasterById(_state.EditedMasterId);
        _state.EditedMasterId = master.Id;
        return master;
    }

    private SlideLayoutTemplate MasterTemplate(SlideMaster master)
    {
        if (_state.MasterLayoutId is { } id && master.Layouts.FirstOrDefault(layout => string.Equals(layout.Id, id, StringComparison.Ordinal)) is { } chosen)
            return chosen;
        var fallback = master.Template(SlideLayout.TitleAndContent);
        _state.MasterLayoutId = fallback.Id;
        return fallback;
    }

    public Control BuildMaster()
    {
        var master = EditedMaster();
        var template = MasterTemplate(master);
        var surface = new DeckMasterSurface(_actions, master, template, _state.MasterObjectScope, _masterSlides.Create("__master__", template), id => _state.MasterSelectedObjectId = id);
        _state.MasterSurface = surface;
        var canvas = new SlideView(_renderer)
        {
            Size = _deck.Size, DeckTheme = _deck.ThemeOfMaster(master), Master = surface.Displayed,
            Editable = true,
        }.Sized(SlideView.PaddingProperty, m => m.SpacingLarge);
        var shown = surface.Slide;
        canvas.Fields = new PulseOffice.Presentations.SlideFieldsFactory().For(_deck, null);
        var elements = master.Elements;
        canvas.Chrome = new SlideChrome(elements.Date ? _texts["deck.master.elements.date"] : null, elements.Footer ? _texts["deck.master.elements.footer"] : null,
            elements.SlideNumber ? _texts["deck.master.elements.number"] : null);
        canvas.Show(shown);
        var chrome = new DeckChromeChoice(_state);
        _state.MasterChrome = () => chrome.OnMaster(canvas, master, template);
        canvas.ChromeMoved += (_, moved) =>
        {
            if (!_actions.IsReadOnly) _state.MasterChrome()?.Move(moved.Bounds);
        };
        canvas.ChromeSelected += (_, _) =>
        {
            _state.MasterChromeKind = canvas.SelectedChrome;
            _host.Reannounce();
        };
        var editable = template.Placeholders.Select((placeholder, index) => (placeholder, index))
            .Where(pair => !pair.placeholder.IsChrome).Select(pair => pair.index).ToList();
        int TemplateIndex(string elementId) =>
            surface.PlaceholderIds.ToList().IndexOf(elementId) is var at && at >= 0 && at < editable.Count ? editable[at] : -1;
        canvas.ElementChangeRequested += (_, change) =>
        {
            if (surface.Owns(change.Element.Id))
            {
                _state.MasterSelectedObjectId = change.Element.Id;
                surface.Move(change.Element.Id, change.Bounds);
                return;
            }
            if (change.Element is not TextElement) return;
            var index = TemplateIndex(change.Element.Id);
            if (index >= 0) _actions.SetPlaceholderBounds(master, template.Id, index, change.Bounds);
        };

        var masters = _deck.Masters.Select(each => new DeckNamedChoice<SlideMaster>(each, each.Name)).ToList();
        var masterPicker = new ComboBox { ItemsSource = masters, SelectedItem = masters.FirstOrDefault(choice => ReferenceEquals(choice.Value, master)) }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(140));
        AutomationProperties.SetName(masterPicker, _texts["deck.master.master"]);
        masterPicker.SelectionChanged += (_, _) =>
        {
            if (masterPicker.SelectedItem is DeckNamedChoice<SlideMaster> { Value: var chosen } && !ReferenceEquals(chosen, master))
            {
                _state.EditedMasterId = chosen.Id;
                _state.MasterLayoutId = null;
                _host.RefreshMode();
            }
        };

        var masterName = new TextBox { Text = master.Name, IsEnabled = !_actions.IsReadOnly, VerticalContentAlignment = VerticalAlignment.Center }.Sized(TextBox.MinWidthProperty, m => m.Scaled(120));
        AutomationProperties.SetName(masterName, _texts["deck.master.masterName"]);
        void CommitMasterName()
        {
            if (!masterName.IsEnabled || string.IsNullOrWhiteSpace(masterName.Text) || masterName.Text.Trim() == master.Name) return;
            _actions.RenameMaster(master, masterName.Text);
        }
        masterName.LostFocus += (_, _) => CommitMasterName();
        masterName.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            CommitMasterName();
            e.Handled = true;
        };

        var layouts = master.Layouts.Select(layout => new DeckNamedChoice<SlideLayoutTemplate>(layout, _layouts.Title(master, layout))).ToList();
        var layoutPicker = new ComboBox { ItemsSource = layouts, SelectedItem = layouts.FirstOrDefault(choice => ReferenceEquals(choice.Value, template)) }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(200));
        AutomationProperties.SetName(layoutPicker, _texts["deck.master.layout"]);
        layoutPicker.SelectionChanged += (_, _) =>
        {
            if (layoutPicker.SelectedItem is DeckNamedChoice<SlideLayoutTemplate> { Value: var chosen } && !ReferenceEquals(chosen, template))
            {
                _state.MasterLayoutId = chosen.Id;
                _state.MasterPlaceholderIndex = null;
                _host.RefreshMode();
            }
        };

        var custom = !_actions.Layouts.Catalog.IsStandard(master, template);
        var nameBox = new TextBox { Text = _layouts.Title(master, template), IsEnabled = custom && !_actions.IsReadOnly, VerticalContentAlignment = VerticalAlignment.Center }.Sized(TextBox.MinWidthProperty, m => m.Scaled(160));
        AutomationProperties.SetName(nameBox, _texts["deck.master.layoutName"]);
        void CommitName()
        {
            if (!nameBox.IsEnabled || string.IsNullOrWhiteSpace(nameBox.Text)) return;
            _actions.Layouts.RenameLayout(master, template.Id, nameBox.Text);
        }
        nameBox.LostFocus += (_, _) => CommitName();
        nameBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            CommitName();
            e.Handled = true;
        };

        var duplicate = ToolButton("deck.layouts.duplicateAction", !_actions.IsReadOnly, () =>
        {
            if (_actions.Layouts.DuplicateLayout(master, template.Id, _texts.FormatPlain("deck.layouts.copyName", _layouts.Title(master, template))) is { } copy)
            {
                _state.MasterLayoutId = copy.Id;
                _host.RefreshMode();
            }
        });
        var delete = ToolButton("deck.layouts.deleteAction", custom && !_actions.IsReadOnly, () =>
        {
            _actions.Layouts.DeleteLayout(master, template.Id);
            _state.MasterLayoutId = null;
            _host.RefreshMode();
        });

        var roles = names.ColorRoles();
        var backgroundPicker = new ComboBox { ItemsSource = roles, SelectedItem = roles.FirstOrDefault(choice => choice.Value == master.Background) };
        backgroundPicker.SelectionChanged += (_, _) =>
        {
            if (backgroundPicker.SelectedItem is DeckNamedChoice<ColorRole> { Value: var role } && role != master.Background)
                _actions.SetMasterBackground(master, role);
        };

        int PlaceholderIndex() => canvas.SelectedElement is TextElement selected ? TemplateIndex(selected.Id) : -1;
        void Restyle(Func<TextParagraph, TextParagraph> change)
        {
            if (_actions.IsReadOnly) return;
            if (_state.MasterChrome() is { } chosen)
            {
                chosen.Commit(chosen.Place with { Seed = change(chosen.Place.Seed) });
                return;
            }
            if (PlaceholderIndex() is var index && index < 0) return;
            _state.MasterPlaceholderIndex = index;
            _actions.SetPlaceholderStyle(master, template.Id, index, change);
        }
        var bold = ToolButton("command.deck.format.bold.title", false, () => Restyle(seed => seed with { Bold = !seed.Bold }));
        var italic = ToolButton("command.deck.format.italic.title", false, () => Restyle(seed => seed with { Italic = !seed.Italic }));
        var grow = ToolButton("command.deck.format.grow.title", false, () => Restyle(seed => seed with { FontSize = Math.Min(400, seed.FontSize + 2) }));
        var shrink = ToolButton("command.deck.format.shrink.title", false, () => Restyle(seed => seed with { FontSize = Math.Max(4, seed.FontSize - 2) }));
        var aligns = new PulseOffice.Text.Rich.Bidi.AlignMirroring();
        var left = ToolButton("command.deck.paragraph.alignLeft.title", false, () => Restyle(seed => seed with { Align = aligns.Physical(TextAlign.Left, seed.Direction) }));
        var centre = ToolButton("command.deck.paragraph.alignCenter.title", false, () => Restyle(seed => seed with { Align = TextAlign.Center }));
        var right = ToolButton("command.deck.paragraph.alignRight.title", false, () => Restyle(seed => seed with { Align = aligns.Physical(TextAlign.Right, seed.Direction) }));
        var bullets = ToolButton("command.deck.paragraph.bullets.title", false, () => Restyle(seed => seed with { Bullet = !seed.Bullet }));
        var major = ToolButton("deck.master.headingFont", false, () => Restyle(seed => seed with { MajorFont = !seed.MajorFont }));
        var colours = names.ColorRoles();
        ColorRole? InkOf() => _state.MasterChrome() is { } chosen ? chosen.Place.Seed.ColorRole
            : PlaceholderIndex() is var at && at >= 0 ? template.Placeholders[at].Seed.ColorRole : null;
        var inkPicker = new ComboBox { ItemsSource = colours, IsEnabled = false };
        AutomationProperties.SetName(inkPicker, _texts["deck.master.textColour"]);
        inkPicker.SelectionChanged += (_, _) =>
        {
            if (inkPicker.SelectedItem is DeckNamedChoice<ColorRole> { Value: var ink } && InkOf() != ink)
                Restyle(seed => seed with { ColorRole = ink, Color = null });
        };
        Control[] styleTools = [bold, italic, grow, shrink, left, centre, right, bullets, major, inkPicker];
        void Enable()
        {
            var at = PlaceholderIndex();
            var onChrome = canvas.SelectedChrome is not null;
            foreach (var tool in styleTools) tool.IsEnabled = (at >= 0 || onChrome && tool != bullets && tool != major) && !_actions.IsReadOnly;
            inkPicker.SelectedItem = at >= 0 ? colours.FirstOrDefault(choice => choice.Value == template.Placeholders[at].Seed.ColorRole)
                : _state.MasterChrome() is { } inked ? colours.FirstOrDefault(choice => choice.Value == inked.Place.Seed.ColorRole) : null;
        }
        var tools = _tools.Build(master, template, surface, canvas, PlaceholderIndex);
        canvas.SelectionChanged += (_, _) =>
        {
            _state.MasterPlaceholderIndex = PlaceholderIndex() is var at && at >= 0 ? at : null;
            _state.MasterSelectedObjectId = canvas.SelectedElement is { } chosen && surface.Owns(chosen.Id) ? chosen.Id : null;
            Enable();
            tools.Refresh();
        };
        if (_state.MasterSelectedObjectId is { } keptObject && shown.Find(keptObject) is { } placedObject)
            canvas.EnsureSelected(placedObject);
        else if (_state.MasterPlaceholderIndex is { } kept && editable.IndexOf(kept) is var position && position >= 0
            && surface.PlaceholderIds.ElementAtOrDefault(position) is { } keptId && shown.Find(keptId) is { } reselected)
            canvas.EnsureSelected(reselected);
        else if (_state.MasterChromeKind is { } keptChrome) canvas.SelectChrome(keptChrome);
        canvas.ChromeSelected += (_, _) => Enable();
        Enable();
        tools.Refresh();
        var chromeKeys = new DeckChromeKeys(new PulseOffice.UI.Controls.Shapes.ObjectNudgeKeys());
        canvas.Focusable = true;
        if (_state.MasterKeepsFocus) canvas.AttachedToVisualTree += (_, _) => canvas.Focus();
        canvas.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key is Key.Delete or Key.Back && e.KeyModifiers == KeyModifiers.None && tools.DeleteSelected())
            {
                e.Handled = true;
                return;
            }
            _state.MasterKeepsFocus = true;
            var taken = chromeKeys.KeyDown(e, canvas, _state.MasterChrome(), _actions.IsReadOnly, new PulseOffice.UI.Controls.Shapes.NudgeSteps(120, 15))
                || chromeKeys.Cycle(e, canvas, new SlideObjectCycle());
            _state.MasterKeepsFocus = false;
            if (taken) return;
            if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0 || e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return;
            if (e.Key == Key.B) Restyle(seed => seed with { Bold = !seed.Bold });
            else if (e.Key == Key.I) Restyle(seed => seed with { Italic = !seed.Italic });
            else return;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var close = ToolButton("command.deck.view.closeMaster.title", true, () => _host.SetViewMode(DeckViewMode.Normal));

        var toolbar = Bar(
            close,
            Labelled(_texts["deck.master.textStyle"], new StackPanel { Orientation = Orientation.Horizontal, Children = { bold, italic, grow, shrink, left, centre, right, bullets, major, inkPicker } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)),
            Labelled(_texts["deck.master.master"], masterPicker),
            Labelled(_texts["deck.master.masterName"], masterName),
            Labelled(_texts["deck.master.layout"], layoutPicker),
            custom ? Labelled(_texts["deck.master.layoutName"], nameBox) : null,
            new StackPanel { Orientation = Orientation.Horizontal, Children = { duplicate, delete } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
            tools.Bar,
            Labelled(_texts["deck.master.backgroundColour"], backgroundPicker));

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(toolbar, 0);
        Grid.SetRow(canvas, 1);
        grid.Children.Add(toolbar);
        grid.Children.Add(canvas);

        return new Border { Child = grid }.Themed(Border.BackgroundProperty, Palette.Keys.Canvas);
    }

    public Control BuildPrintMaster(PrintMasterKind kind)
    {
        var view = new PrintMasterView(_renderer, _handoutLayout, _texts["deck.printMaster.notesSample"]) { Deck = _deck, Kind = kind };
        view.BoxChanged += (_, change) =>
        {
            var master = _deck.NotesMaster;
            _actions.SetNotesMaster(change.Box == NotesMasterBox.Slide ? master with { SlideBox = change.Bounds } : master with { NotesBox = change.Bounds });
            view.InvalidateVisual();
        };

        var notes = kind == PrintMasterKind.Notes;
        string Header() => notes ? _deck.NotesMaster.Header : _deck.Handout.Header;
        string Footer() => notes ? _deck.NotesMaster.Footer : _deck.Handout.Footer;
        bool Number() => notes ? _deck.NotesMaster.PageNumber : _deck.Handout.PageNumber;

        void Apply(string? header = null, string? footer = null, bool? number = null, double? size = null, int? perPage = null)
        {
            if (notes)
                _actions.SetNotesMaster(_deck.NotesMaster with
                {
                    Header = header ?? _deck.NotesMaster.Header,
                    Footer = footer ?? _deck.NotesMaster.Footer,
                    PageNumber = number ?? _deck.NotesMaster.PageNumber,
                    FontSize = size ?? _deck.NotesMaster.FontSize,
                });
            else
                _actions.SetHandoutMaster(_deck.Handout with
                {
                    Header = header ?? _deck.Handout.Header,
                    Footer = footer ?? _deck.Handout.Footer,
                    PageNumber = number ?? _deck.Handout.PageNumber,
                    SlidesPerPage = perPage ?? _deck.Handout.SlidesPerPage,
                });
            view.InvalidateVisual();
        }

        var header = new TextBox { Text = Header(), VerticalContentAlignment = VerticalAlignment.Center }.Sized(TextBox.WidthProperty, m => m.Scaled(180));
        header.LostFocus += (_, _) => Apply(header: header.Text ?? string.Empty);
        var footer = new TextBox { Text = Footer(), VerticalContentAlignment = VerticalAlignment.Center }.Sized(TextBox.WidthProperty, m => m.Scaled(180));
        footer.LostFocus += (_, _) => Apply(footer: footer.Text ?? string.Empty);
        var number = new CheckBox { Content = _texts["deck.printMaster.pageNumber"], IsChecked = Number(), VerticalAlignment = VerticalAlignment.Center };
        number.IsCheckedChanged += (_, _) => Apply(number: number.IsChecked == true);

        Control extra;
        if (notes)
        {
            var size = new NumberBox(new NumberEntry(new NumericBounds(6, 48), true, System.Globalization.CultureInfo.CurrentCulture), _deck.NotesMaster.FontSize);
            size.ValueCommitted += (_, value) => Apply(size: value);
            extra = Labelled(_texts["deck.printMaster.fontSize"], size);
        }
        else
        {
            var choices = HandoutMaster.Choices;
            var picker = new ComboBox { ItemsSource = choices, SelectedItem = _handoutLayout.Nearest(_deck.Handout.SlidesPerPage) };
            picker.SelectionChanged += (_, _) => { if (picker.SelectedItem is int value) Apply(perPage: value); };
            extra = Labelled(_texts["deck.printMaster.slidesPerPage"], picker);
        }

        var toolbar = Bar(Labelled(_texts["deck.printMaster.header"], header), Labelled(_texts["deck.printMaster.footer"], footer), extra, number);

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(toolbar, 0);
        Grid.SetRow(view, 1);
        grid.Children.Add(toolbar);
        grid.Children.Add(view);
        return new Border { Child = grid }.Themed(Border.BackgroundProperty, Palette.Keys.Canvas);
    }

    private Control Bar(params Control?[] fields)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingLarge).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        row.Children.AddRange(fields.OfType<Control>());
        return new Border
        {
            Child = row,
            BorderThickness = new Thickness(0, 0, 0, 1),
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingSmall)).Themed(Border.BackgroundProperty, Palette.Keys.Surface).Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }

    private Button ToolButton(string key, bool enabled, Action run)
    {
        var button = new Button { Content = _texts[key], IsEnabled = enabled, VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => run();
        return button;
    }

    private Control Labelled(string label, Control control) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
            control,
        },
    }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
}
