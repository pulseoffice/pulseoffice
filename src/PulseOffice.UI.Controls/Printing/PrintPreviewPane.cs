using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Printing;

public sealed class PrintPreviewPane : UserControl
{
    private static readonly double[] ZoomSteps = [0.25, 0.5, 0.75, 1.0, 1.5, 2.0, 3.0];

    private readonly IPreviewSpreads _spreads;
    private readonly PrintPagesView _pages;
    private readonly TextBlock _label = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = Avalonia.Media.TextAlignment.Center }.Sized(TextBlock.MinWidthProperty, m => m.Scaled(120));
    private readonly ComboBox _zoom = new ComboBox().Sized(ComboBox.MinWidthProperty, m => m.Scaled(130));
    private readonly ComboBox _layout = new ComboBox().Sized(ComboBox.MinWidthProperty, m => m.Scaled(150));
    private readonly ITextCatalog _texts;

    public PrintPreviewPane(ITextCatalog texts, IPageCanvasFactory canvases)
        : this(texts, new PreviewSpreads(), canvases)
    {
    }

    public PrintPreviewPane(ITextCatalog texts, IPreviewSpreads spreads, IPageCanvasFactory canvases)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _spreads = spreads ?? throw new ArgumentNullException(nameof(spreads));
        Focusable = true;
        Avalonia.Automation.AutomationProperties.SetName(this, texts["print.preview.pagesName"]);

        _pages = new PrintPagesView(spreads, canvases);

        _layout.ItemsSource = new[] { texts["print.preview.single"], texts["print.preview.facing"], texts["print.preview.grid"], texts["print.preview.book"] };
        _layout.SelectedIndex = 0;
        Avalonia.Automation.AutomationProperties.SetName(_layout, texts["print.preview.layoutName"]);
        Avalonia.Automation.AutomationProperties.SetName(_zoom, texts["print.preview.zoomName"]);
        _layout.SelectionChanged += (_, _) => ApplyLayout();

        var zooms = new List<string> { texts["print.preview.fit"], texts["print.preview.fitWidth"] };
        zooms.AddRange(ZoomSteps.Select(step => PulseOffice.Localization.PercentText.Of(step * 100, System.Globalization.CultureInfo.CurrentCulture)));
        _zoom.ItemsSource = zooms;
        _zoom.SelectedIndex = 0;
        _zoom.SelectionChanged += (_, _) => ApplyZoom();

        var bar = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);

        bar.Children.Add(new GlyphButton(InterfaceGlyphs.First, texts["print.preview.firstPage"], () => Show(0)));
        bar.Children.Add(new GlyphButton(InterfaceGlyphs.ChevronLeft, texts["print.preview.previous"], () => Move(-1)));
        bar.Children.Add(_label);
        bar.Children.Add(new GlyphButton(InterfaceGlyphs.ChevronRight, texts["print.preview.next"], () => Move(1)));
        bar.Children.Add(new GlyphButton(InterfaceGlyphs.Last, texts["print.preview.lastPage"], () => Show(PageCount - 1)));
        bar.Children.Add(new Border().Sized(Border.WidthProperty, m => m.SpacingLarge));
        bar.Children.Add(_layout);
        bar.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new GlyphButton(InterfaceGlyphs.Minus, texts["print.preview.zoomOut"], () => ZoomBy(1 / 1.25)),
                _zoom,
                new GlyphButton(InterfaceGlyphs.Plus, texts["print.preview.zoomIn"], () => ZoomBy(1.25)),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall));

        var surface = new Border
        {
            Child = new ScrollViewer
            {
                Content = _pages,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            },
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        var root = new DockPanel { LastChildFill = true };
        var top = new Border
        {
            Child = bar,
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(surface);
        Content = root;
    }

    public IPrintableDocument? Document
    {
        get => _pages.Document;
        set
        {
            var first = _pages.First;
            _pages.Document = value;
            Show(first);
        }
    }

    public int FirstVisiblePage => _pages.First;

    public string PageLabel => _label.Text ?? string.Empty;

    private int PageCount => _pages.Document?.PageCount ?? 0;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Source is ComboBox) return;
        switch (e.Key)
        {
            case Key.PageDown or Key.Right or Key.Down:
                Move(1);
                e.Handled = true;
                break;
            case Key.PageUp or Key.Left or Key.Up:
                Move(-1);
                e.Handled = true;
                break;
            case Key.Home:
                Show(0);
                e.Handled = true;
                break;
            case Key.End:
                Show(PageCount - 1);
                e.Handled = true;
                break;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            ZoomBy(e.Delta.Y > 0 ? 1.15 : 1 / 1.15);
            e.Handled = true;
        }
        base.OnPointerWheelChanged(e);
    }

    public void Move(int direction) =>
        Show(_spreads.Step(CurrentLayout, _pages.First, _pages.Columns, _pages.Rows, direction, PageCount));

    public void Show(int page)
    {
        if (PageCount == 0)
        {
            _label.Text = string.Empty;
            return;
        }
        _pages.First = _spreads.Align(CurrentLayout, Math.Clamp(page, 0, PageCount - 1), _pages.Columns, _pages.Rows);
        var visible = _pages.Visible;
        _label.Text = visible.Count <= 1
            ? _texts.Format("print.preview.page", (visible.Count == 0 ? _pages.First : visible[0]) + 1, PageCount)
            : _texts.Format("print.preview.pages", visible[0] + 1, visible[^1] + 1, PageCount);
    }

    private PreviewLayout CurrentLayout => _layout.SelectedIndex switch
    {
        1 => PreviewLayout.Facing,
        2 => PreviewLayout.Grid,
        3 => PreviewLayout.Book,
        _ => PreviewLayout.Single,
    };

    private void ApplyLayout()
    {
        _pages.Layout = CurrentLayout;
        Show(_pages.First);
    }

    private void ApplyZoom()
    {
        _pages.Zoom = _zoom.SelectedIndex switch
        {
            0 => PreviewZoom.Fit,
            1 => PreviewZoom.FitWidth,
            _ => PreviewZoom.Factor,
        };
        if (_pages.Zoom == PreviewZoom.Factor) _pages.Factor = ZoomSteps[Math.Clamp(_zoom.SelectedIndex - 2, 0, ZoomSteps.Length - 1)];
        _pages.HorizontalAlignment = _pages.Zoom == PreviewZoom.Factor ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        _pages.VerticalAlignment = _pages.Zoom == PreviewZoom.Fit ? VerticalAlignment.Stretch : VerticalAlignment.Top;
    }

    private void ZoomBy(double ratio)
    {
        var current = _pages.Zoom == PreviewZoom.Factor ? _pages.Factor : 1;
        var target = Math.Clamp(current * ratio, ZoomSteps[0], ZoomSteps[^1]);
        var nearest = Array.IndexOf(ZoomSteps, ZoomSteps.OrderBy(step => Math.Abs(step - target)).First());
        if (nearest + 2 == _zoom.SelectedIndex) nearest = Math.Clamp(nearest + (ratio > 1 ? 1 : -1), 0, ZoomSteps.Length - 1);
        _zoom.SelectedIndex = nearest + 2;
    }
}
