using PulseOffice.Foundation.Text;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Templates;

public sealed record TemplateCard(
    string Key, string Name, string ModuleKey, string ModuleName, string AccentHex, DateTime? Modified, Func<IPrintableDocument?> Pages,
    string? Category = null);

public sealed record TemplateFolderHint(string Folder, Action OpenFolder);

public sealed class TemplateThumbnailPainter(IPageCanvasFactory canvases) : IThumbnailPainter<TemplateCard>
{
    public Control Create(TemplateCard item, Size size)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new PageThumbnail(item.Pages, Color.Parse(item.AccentHex), Initial(item), canvases) { Width = size.Width, Height = size.Height };
    }

    public void Repaint(Control thumbnail, TemplateCard item) => thumbnail.InvalidateVisual();

    private string Initial(TemplateCard item) =>
        item.ModuleName.Length > 0 ? HeadingCase.Capitals(item.ModuleName)[..1] : string.Empty;
}

public sealed class TemplateGalleryView : UserControl, IDialogContent, IDialogFooterOwner, IDialogAccentSource
{
    private const string AllKey = "all";

    private readonly IReadOnlyList<TemplateCard> _cards;
    private readonly ITextCatalog _texts;
    private readonly IGalleryNavigator _navigator;
    private readonly IThumbnailPainter<TemplateCard> _painter;
    private readonly IPageCanvasFactory _canvases;
    private readonly ContentControl _galleryHost = new();
    private readonly ContentControl _previewHost = new ContentControl().Sized(ContentControl.HeightProperty, m => m.Scaled(300)).Sized(ContentControl.WidthProperty, m => m.Scaled(260));
    private readonly TextBlock _name;
    private readonly TextBlock _details;
    private readonly TextBlock _pages;
    private readonly Border _module;
    private readonly TextBlock _moduleText;
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Button _confirm;
    private PageThumbnail? _large;
    private TemplateCard? _selected;

    public TemplateGalleryView(
        IReadOnlyList<TemplateCard> cards, ITextCatalog texts, IGalleryNavigator navigator, IPageCanvasFactory canvases, IThumbnailPainter<TemplateCard>? painter = null,
        TemplateFolderHint? emptyHint = null, string? initialModule = null)
    {
        _cards = cards ?? throw new ArgumentNullException(nameof(cards));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        _canvases = canvases ?? throw new ArgumentNullException(nameof(canvases));
        _painter = painter ?? new TemplateThumbnailPainter(canvases);

        var modules = cards.GroupBy(card => card.ModuleKey).Select(group => group.First()).ToList();
        var initial = modules.FindIndex(card => card.ModuleKey == initialModule) + 1;
        Filter = new IconChoiceGroup(
            [new IconChoice(AllKey, string.Empty, texts["template.filter.all"]),
             .. modules.Select(card => new IconChoice(card.ModuleKey, string.Empty, card.ModuleName))],
            null, texts["template.filter.module"], initial, showLabels: true);
        Filter.SelectionChanged += (_, _) => ShowGallery();

        _name = new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 2);
        _moduleText = new TextBlock { FontWeight = FontWeight.SemiBold, Foreground = Brushes.White }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _module = new Border
        {
            Padding = new Thickness(7, 1),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _moduleText,
        };
        _details = new TextBlock { TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _pages = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = Avalonia.Media.TextAlignment.Center }.Sized(TextBlock.MinWidthProperty, m => m.Scaled(60)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _previous = Small(PulseOffice.UI.Icons.InterfaceGlyphs.ChevronLeft, texts["template.preview.previous"], -1);
        _next = Small(PulseOffice.UI.Icons.InterfaceGlyphs.ChevronRight, texts["template.preview.next"], 1);

        var paging = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        paging.Children.Add(_previous);
        paging.Children.Add(_pages);
        paging.Children.Add(_next);

        var preview = new StackPanel().Sized(StackPanel.WidthProperty, m => m.Scaled(280)).Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        preview.Children.Add(new Border
        {
            Child = _previewHost,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken));
        preview.Children.Add(paging);
        preview.Children.Add(_name);
        preview.Children.Add(_module);
        preview.Children.Add(_details);

        var left = new DockPanel { LastChildFill = true };
        var filterRow = new Border { Child = Filter }.Sized(Border.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));
        DockPanel.SetDock(filterRow, Dock.Top);
        var empty = cards.Count == 0;
        if (!empty) left.Children.Add(filterRow);
        left.Children.Add(empty && emptyHint is not null ? EmptyState(emptyHint) : _galleryHost);

        var grid = new Grid().SizedColumns(empty ? "*" : "*,20,Auto");
        grid.Children.Add(left);
        if (!empty)
        {
            var previewScroll = new ScrollViewer { Content = preview, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            Grid.SetColumn(previewScroll, 2);
            grid.Children.Add(previewScroll);
        }
        Content = new PulseOffice.UI.Controls.Dialogs.PreferredHeight(grid, 420);

        Footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["template.create"], Confirm, out _confirm, primary: true);

        ShowGallery();
    }

    public event EventHandler<object?>? Completed;

    public Button? OpenFolderButton { get; private set; }

    private Control EmptyState(TemplateFolderHint hint)
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(StackPanel.MaxWidthProperty, m => m.Scaled(420)).Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        panel.Children.Add(new TextBlock
        {
            Text = _texts["template.empty.title"],
            FontWeight = FontWeight.SemiBold,
            TextAlignment = Avalonia.Media.TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 2));
        panel.Children.Add(new TextBlock
        {
            Text = _texts.Format("template.empty.explanation", hint.Folder, string.Join(" > ", _texts["menu.file"], _texts["menu.file.document"], _texts["command.shell.file.saveAsTemplate.title"].TrimEnd('…'))),
            TextAlignment = Avalonia.Media.TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        OpenFolderButton = new Button { Content = _texts["template.empty.openFolder"], HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(OpenFolderButton, _texts["template.empty.openFolder"]);
        OpenFolderButton.Click += (_, _) => hint.OpenFolder();
        panel.Children.Add(OpenFolderButton);
        return panel;
    }

    public Control? Footer { get; }

    public IconChoiceGroup Filter { get; }

    public ThumbnailGallery<TemplateCard>? Gallery { get; private set; }

    public TemplateCard? Selected => _selected;

    public string? Details => _details.Text;

    public PageThumbnail? LargePreview => _large;

    public void Confirm()
    {
        if (_selected is { } chosen) Completed?.Invoke(this, chosen);
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (Gallery?.TileOf(Math.Max(0, Gallery.SelectedIndex)) is { } tile) tile.Focus();
    }

    private void ShowGallery()
    {
        var key = Filter.SelectedKey ?? AllKey;
        var shown = _cards.Where(card => key == AllKey || card.ModuleKey == key).ToList();

        Gallery = new ThumbnailGallery<TemplateCard>(
            [.. shown.Select(card => new ThumbnailGalleryItem<TemplateCard>(
                card, card.Name, card.Category ?? (key == AllKey ? card.ModuleName : null), card.ModuleName))],
            _painter, _navigator,
            new ThumbnailGalleryOptions
            {
                TileWidth = 128,
                ThumbnailHeight = 150,
                Filterable = true,
                FilterPlaceholder = _texts["template.search"],
                EmptyText = _texts["template.search.none"],
                Scrolls = true,
                MaxViewportHeight = 400,
                Columns = 4,
                AccessibleName = _texts["template.gallery"],
            });
        Gallery.SelectionChanged += (_, card) => Show(card);
        Gallery.Invoked += (_, card) =>
        {
            Show(card);
            Confirm();
        };

        _galleryHost.Content = Gallery;

        var initial = shown.Contains(_selected!) ? _selected : shown.FirstOrDefault();
        if (initial is not null) Gallery.Select(initial);
        Show(initial);
    }

    public PulseOffice.Foundation.Modules.ModuleKind? AccentModule =>
        _selected is { } card && Enum.TryParse<PulseOffice.Foundation.Modules.ModuleKind>(card.ModuleKey, out var module) ? module : null;

    public event EventHandler? AccentModuleChanged;

    private void Show(TemplateCard? card)
    {
        var before = AccentModule;
        _selected = card;
        if (AccentModule != before) AccentModuleChanged?.Invoke(this, EventArgs.Empty);
        _confirm.IsEnabled = card is not null;

        if (card is null)
        {
            _large = null;
            _previewHost.Content = null;
            _name.Text = string.Empty;
            _module.IsVisible = false;
            _details.Text = string.Empty;
            _pages.Text = string.Empty;
            _previous.IsEnabled = _next.IsEnabled = false;
            return;
        }

        _large = new PageThumbnail(card.Pages, Color.Parse(card.AccentHex), card.ModuleName.Length > 0 ? card.ModuleName[..1] : string.Empty, _canvases);
        AutomationProperties.SetName(_large, card.Name);
        _previewHost.Content = _large;
        _name.Text = card.Name;
        _module.IsVisible = true;
        _module.Background = new SolidColorBrush(Color.Parse(card.AccentHex));
        _moduleText.Text = card.ModuleName;
        _details.Text = card.Modified is { } modified ? _texts.Format("template.modified", modified.ToString("g", CultureInfo.CurrentCulture)) : _texts["template.builtIn"];
        Turn(0);
    }

    private void Turn(int direction)
    {
        if (_large is null) return;

        _large.Page += direction;
        var count = _large.PageCount;
        _pages.Text = count > 0 ? _texts.Format("template.preview.page", _large.Page + 1, count) : _texts["template.preview.none"];
        _previous.IsEnabled = _large.Page > 0;
        _next.IsEnabled = _large.Page < count - 1;
    }

    private Button Small(PulseOffice.UI.Icons.IconGeometry glyph, string name, int direction)
    {
        var button = new GlyphButton(glyph, name, () => Turn(direction)) { BorderThickness = new Thickness(1) };
        button.Classes.Remove("ribbon");
        button.Classes.Add("dialogQuiet");
        return button;
    }
}
