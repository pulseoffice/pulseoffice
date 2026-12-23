using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public interface IShowSteering
{
    void Previous();

    void Next();

    void Show(Slide slide);

    void ToggleBlack();

    void End();

    IReadOnlyList<Slide> Slides { get; }

    Slide? Shown { get; }

    bool Blank { get; }
}

public sealed class ShowControls : Border
{
    private static readonly TimeSpan Lingering = TimeSpan.FromSeconds(3);

    private const double Faded = 0.94;

    private readonly IShowSteering _show;
    private readonly ShowPointerTools _pointer;
    private readonly ITextCatalog _texts;
    private readonly DeckSlideTitles _titles = new();
    private readonly DispatcherTimer _hide;
    private readonly Dictionary<ShowPointer, ToggleButton> _tools = [];
    private ContextMenu? _menu;

    public ShowControls(IShowSteering show, ShowPointerTools pointer, ITextCatalog texts)
    {
        _show = show ?? throw new ArgumentNullException(nameof(show));
        _pointer = pointer ?? throw new ArgumentNullException(nameof(pointer));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        var slides = Button(InterfaceGlyphs.Slides, "deck.show.allSlides", () => { });
        slides.Click += (_, _) => OpenAt(slides, SlideItems());
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children =
            {
                Button(InterfaceGlyphs.ChevronLeft, "deck.presenter.previousStep", _show.Previous),
                Button(InterfaceGlyphs.ChevronRight, "deck.presenter.nextStep", _show.Next),
                Tool(ShowPointer.Pen, InterfaceGlyphs.Pen, "deck.show.pen"),
                Tool(ShowPointer.Highlighter, InterfaceGlyphs.Highlighter, "deck.show.highlighter"),
                Tool(ShowPointer.Laser, InterfaceGlyphs.Pointer, "deck.show.laser"),
                slides,
                Button(InterfaceGlyphs.BlackScreen, "deck.show.black", _show.ToggleBlack),
                Button(InterfaceGlyphs.Leave, "deck.show.end", _show.End),
            },
        };
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Bottom;
        this.Sized(ShowControls.MarginProperty, m => new Thickness(m.SpacingLarge));
        this.Sized(ShowControls.PaddingProperty, m => new Thickness(m.SpacingSmall / 2));
        this.Sized(ShowControls.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight + 2));
        BorderThickness = new Thickness(1);
        ZIndex = 20;
        Opacity = Faded;
        IsVisible = false;
        this.Themed(BackgroundProperty, Palette.Keys.Surface).Themed(BorderBrushProperty, Palette.Keys.Border);
        AutomationProperties.SetName(this, texts["deck.show.tools"]);
        PointerPressed += (_, e) => e.Handled = true;

        _hide = new DispatcherTimer { Interval = Lingering };
        _hide.Tick += (_, _) =>
        {
            if (IsPointerOver || _menu is { IsOpen: true }) return;
            Conceal();
        };
        _pointer.Changed += (_, _) => Refresh();
    }

    public bool MenuOpen => _menu is { IsOpen: true };

    public void Reveal()
    {
        IsVisible = true;
        _hide.Stop();
        _hide.Start();
    }

    public void Conceal()
    {
        _hide.Stop();
        IsVisible = false;
    }

    public void OpenMenu(Control host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Show(BuildMenu(), host, PlacementMode.Pointer);
    }

    public ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item("deck.presenter.nextStep", _show.Next, "→"));
        menu.Items.Add(Item("deck.presenter.previousStep", _show.Previous, "←"));
        var all = new MenuItem { Header = _texts["deck.show.goTo"] };
        foreach (var item in SlideItems()) all.Items.Add(item);
        all.IsEnabled = all.Items.Count > 0;
        menu.Items.Add(all);
        menu.Items.Add(new Separator());
        menu.Items.Add(Checked("deck.show.pen", _pointer.Tool == ShowPointer.Pen, () => _pointer.Choose(ShowPointer.Pen), "P"));
        menu.Items.Add(Checked("deck.show.highlighter", _pointer.Tool == ShowPointer.Highlighter, () => _pointer.Choose(ShowPointer.Highlighter), "I"));
        menu.Items.Add(Checked("deck.show.laser", _pointer.Tool == ShowPointer.Laser, () => _pointer.Choose(ShowPointer.Laser), "L"));
        var erase = Item("deck.show.erase", _pointer.Erase, "E");
        erase.IsEnabled = _pointer.Ink.Children.Count > 0;
        menu.Items.Add(erase);
        menu.Items.Add(new Separator());
        menu.Items.Add(Checked("deck.show.black", _show.Blank, _show.ToggleBlack, "B"));
        menu.Items.Add(Item("deck.show.end", _show.End, "Esc"));
        return menu;
    }

    private IReadOnlyList<MenuItem> SlideItems() =>
        [.. _show.Slides.Select((slide, index) =>
        {
            var item = new MenuItem { Header = $"{index + 1}  {_titles.Of(slide, _texts)}" };
            if (ReferenceEquals(slide, _show.Shown)) item.FontWeight = FontWeight.SemiBold;
            item.Click += (_, _) => _show.Show(slide);
            return item;
        })];

    private void OpenAt(Control host, IReadOnlyList<MenuItem> items)
    {
        var menu = new ContextMenu { MaxHeight = 480 };
        foreach (var item in items) menu.Items.Add(item);
        Show(menu, host, PlacementMode.TopEdgeAlignedLeft);
    }

    private void Show(ContextMenu menu, Control host, PlacementMode placement)
    {
        _menu?.Close();
        _menu = menu;
        menu.Placement = placement;
        host.ContextMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(host.ContextMenu, menu)) host.ContextMenu = null;
            TopLevel.GetTopLevel(this)?.Focus();
        };
        menu.Open(host);
    }

    private MenuItem Item(string key, Action run, string shortcut)
    {
        var item = new MenuItem { Header = Labelled(_texts[key], shortcut) };
        AutomationProperties.SetName(item, _texts[key]);
        item.Click += (_, _) => run();
        return item;
    }

    private MenuItem Checked(string key, bool on, Action run, string shortcut)
    {
        var item = Item(key, run, shortcut);
        item.ToggleType = MenuItemToggleType.CheckBox;
        item.IsChecked = on;
        return item;
    }

    private Control Labelled(string text, string shortcut)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.MinWidthProperty, m => m.Scaled(200)).Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        var keys = new TextBlock { Text = shortcut }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(keys, 1);
        row.Children.Add(new TextBlock { Text = text });
        row.Children.Add(keys);
        return row;
    }

    private Button Button(IconGeometry glyph, string key, Action run)
    {
        var button = new Button();
        button.Click += (_, _) => run();
        return Dressed(button, glyph, key);
    }

    private ToggleButton Tool(ShowPointer tool, IconGeometry glyph, string key)
    {
        var button = new ToggleButton();
        button.Click += (_, _) => _pointer.Choose(tool);
        _tools[tool] = button;
        return Dressed(button, glyph, key);
    }

    private T Dressed<T>(T button, IconGeometry glyph, string key) where T : Button
    {
        button.Content = new IconView(glyph, m => m.IconSize + 2).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary);
        button.Sized(Avalonia.Controls.Button.PaddingProperty, m => new Thickness(m.SpacingSmall + 2));
        button.BorderThickness = new Thickness(0);
        button.Focusable = false;
        AutomationProperties.SetName(button, _texts[key]);
        ToolTip.SetTip(button, _texts[key]);
        return button;
    }

    private void Refresh()
    {
        foreach (var (tool, button) in _tools) button.IsChecked = _pointer.Tool == tool;
    }
}
