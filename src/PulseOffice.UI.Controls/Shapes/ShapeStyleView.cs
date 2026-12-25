using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fills;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shapes;

public sealed record StyledOutline(ShapeOutline Outline, ShapeStyle Style)
{
    public string? Text { get; init; }

    public double RotationDegrees { get; init; }
}

public sealed class ShapeStyleView : UserControl, Panels.ILivePreviewContent, IDialogFooterOwner
{
    public Control? Footer { get; }

    private readonly ITextCatalog _texts;
    private readonly Preview _preview;

    private StyledOutline _shape;

    private readonly IFillEditors _fills;

    public ShapeStyleView(
        StyledOutline shape, ITextCatalog texts, Fonts.IFontPickerFactory fonts,
        int initialSection = 0,
        IShapeRenderer? renderer = null,
        Objects.IRasterImageFiles? images = null,
        IFillEditors? fills = null,
        bool inPanel = false)
    {
        _fills = fills ?? new FillEditors(texts, images);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(texts);

        ArgumentNullException.ThrowIfNull(fonts);
        _shape = shape;
        _texts = texts;

        _preview = new Preview(shape, renderer ?? new ShapeRenderer()).Sized(Preview.HeightProperty, m => m.Scaled(150)).Sized(Preview.WidthProperty, m => m.Scaled(190));

        var sections = new ShapeStyleSections(texts, fonts, _fills, images, () => _shape, (_, change) => Update(change));
        Control[] pages =
        [
            Page(sections.Fill()),
            Page(sections.Line()),
            Page(sections.Effects()),
            Page(sections.Text()),
        ];
        string[] titles = ["shape.section.fill", "shape.section.line", "shape.section.effects", "shape.section.text"];
        Footer = new DialogFooter()
            .WithCancel(texts["dialog.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["dialog.confirm"], () => Completed?.Invoke(this, _shape), primary: true);
        if (inPanel)
        {
            Content = Stacked(pages, titles, initialSection);
            return;
        }
        var first = Math.Clamp(initialSection, 0, pages.Length - 1);
        var host = new Panel().Sized(Panel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        foreach (var page in pages) host.Children.Add(page);
        var strip = new PageTabStrip([.. titles.Select(key => _texts[key])], first) { ListName = _texts["a11y.sections"] };
        void Reveal(int index)
        {
            for (var i = 0; i < pages.Length; i++) pages[i].IsVisible = i == index;
        }
        strip.SelectionChanged += (_, index) => Reveal(index);
        Reveal(first);
        var tabbed = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(strip, Dock.Top);
        tabbed.Children.Add(strip);
        tabbed.Children.Add(host);

        var layout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };

        layout.Children.Add(tabbed);

        var previewBox = new Border
        {
            Child = _preview,
            VerticalAlignment = VerticalAlignment.Top,
        }
            .Sized(Border.MarginProperty, m => new Thickness(m.SpacingMedium, 0, 0, 0))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        Grid.SetColumn(previewBox, 1);
        layout.Children.Add(previewBox);

        Content = layout;
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public object? PreviewResult() => _shape;

    private StackPanel Stacked(Control[] pages, string[] titles, int initialSection)
    {
        var stack = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        var accordion = new PulseOffice.UI.Controls.Panels.ExpanderAccordion();
        var first = Math.Clamp(initialSection, 0, pages.Length - 1);
        for (var index = 0; index < pages.Length; index++)
        {
            if (pages[index] is ScrollViewer { Content: Control inner } scroller)
            {
                scroller.Content = null;
                pages[index] = inner;
            }
            var expander = new Expander
            {
                Header = _texts[titles[index]],
                Content = pages[index],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsExpanded = index == first,
            };
            Avalonia.Automation.AutomationProperties.SetName(expander, _texts[titles[index]]);
            stack.Children.Add(accordion.Add(expander));
        }
        return stack;
    }

    private ScrollViewer Page(Control content) => new ScrollViewer
    {
        Content = content,
    }.Sized(ScrollViewer.HeightProperty, m => 300 * m.DialogScale).Sized(ScrollViewer.PaddingProperty, m => new Thickness(0, m.SpacingSmall, m.SpacingSmall, 0));

    private void Update(Func<StyledOutline, StyledOutline> change)
    {
        _shape = change(_shape);
        _preview.Show(_shape);
        PreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Preview : PictureSurface
    {
        private readonly IShapeRenderer _renderer;

        private StyledOutline _shape;

        public Preview(StyledOutline shape, IShapeRenderer renderer)
        {
            _shape = shape;
            _renderer = renderer;
        }

        public void Show(StyledOutline shape)
        {
            _shape = shape;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            var bounds = new Rect(Bounds.Size).Deflate(18);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            _renderer.Render(
                context,
                _shape.Outline,
                _shape.Style,
                Matrix.CreateTranslation(bounds.X, bounds.Y),
                _shape.Text,
                bounds);
        }
    }
}

public interface IShapeStyleEditors
{
    ShapeStyleView Create(StyledOutline shape, int initialSection = 0);

    ShapeStyleView CreatePanel(StyledOutline shape);
}

public sealed class ShapeStyleEditors(
    ITextCatalog texts, Fonts.IFontPickerFactory fonts, IShapeRenderer renderer, IFillEditors fills, Objects.IRasterImageFiles? images = null) : IShapeStyleEditors
{
    public ShapeStyleView Create(StyledOutline shape, int initialSection = 0) =>
        new(shape, texts, fonts, initialSection: initialSection, renderer: renderer, images: images, fills: fills);

    public ShapeStyleView CreatePanel(StyledOutline shape) =>
        new(shape, texts, fonts, renderer: renderer, images: images, fills: fills, inPanel: true);
}
