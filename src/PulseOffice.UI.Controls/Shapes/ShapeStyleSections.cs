using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fills;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shapes;

public sealed class ShapeStyleSections(
    ITextCatalog texts,
    Fonts.IFontPickerFactory fonts,
    IFillEditors fills,
    Objects.IRasterImageFiles? images,
    Func<StyledOutline> current,
    Action<string, Func<StyledOutline, StyledOutline>> update,
    bool withContentFields = true,
    IDialogParts? parts = null)
{
    private readonly ITextCatalog _texts = texts;
    private readonly Fonts.IFontPickerFactory _fonts = fonts;
    private readonly IFillEditors _fills = fills;
    private readonly Objects.IRasterImageFiles? _images = images;
    private readonly IDialogParts _parts = parts ?? new DialogParts(null);

    private string _field = string.Empty;

    private StyledOutline Current => current();

    private void In(string field, Action change)
    {
        _field = field;
        change();
    }

    private void Update(Func<StyledOutline, StyledOutline> change) => update(_field, change);

    private void Style(Func<ShapeStyle, ShapeStyle> change) =>
        Update(shape => shape with { Style = change(shape.Style) });

    public Control Fill()
    {
        FillPage[] pages = _images is not null || Current.Style.Fill.Kind == ShapeFillKind.Bitmap
            ? [FillPage.None, FillPage.Solid, FillPage.Gradient, FillPage.Pattern, FillPage.Hatch, FillPage.Image]
            : [FillPage.None, FillPage.Solid, FillPage.Gradient, FillPage.Pattern, FillPage.Hatch];
        var editor = _fills.Create(Current.Style.Fill, new FillEditorOptions(pages) { ShowPreview = false });
        editor.FillChanged += (_, fill) => In("shape.section.fill", () => Style(style => style.Filled(fill)));
        return editor;
    }

    public Control Line()
    {
        var panel = Section();

        var dashes = Enum.GetValues<ShapeStrokeStyle>();

        panel.Children.Add(Choice("shape.line.dash",
            [.. dashes.Select(dash => _texts[$"shape.line.dash.{Lower(dash)}"])],
            Array.IndexOf(dashes, Current.Style.Line.Dash),
            index => Style(style => style with { Line = style.Line with { Dash = dashes[index] } })));

        panel.Children.Add(Label("shape.line.colour"));

        panel.Children.Add(Colour("shape.line.colour", Current.Style.Line.ColorHex, Current.Style.Line.Opacity,
            (colour, opacity) => Style(style => style with
            {
                Line = style.Line with { ColorHex = colour, Opacity = opacity },
            })));

        panel.Children.Add(Number("shape.line.width", Current.Style.Line.Width.ToPoints(), 0, 40,
            value => Style(style => style with
            {
                Line = style.Line with { Width = Twip.FromPoints(value) },
            })));

        var caps = Enum.GetValues<LineCapStyle>();

        panel.Children.Add(Choice("shape.line.cap",
            [.. caps.Select(cap => _texts[$"shape.line.cap.{Lower(cap)}"])],
            Array.IndexOf(caps, Current.Style.Line.Cap),
            index => Style(style => style with { Line = style.Line with { Cap = caps[index] } })));

        var joins = Enum.GetValues<LineJoinStyle>();

        panel.Children.Add(Choice("shape.line.join",
            [.. joins.Select(join => _texts[$"shape.line.join.{Lower(join)}"])],
            Array.IndexOf(joins, Current.Style.Line.Join),
            index => Style(style => style with { Line = style.Line with { Join = joins[index] } })));

        var arrows = Enum.GetValues<ArrowEnd>();

        panel.Children.Add(Choice("shape.line.startArrow",
            [.. arrows.Select(arrow => _texts[$"shape.arrow.{Lower(arrow)}"])],
            Array.IndexOf(arrows, Current.Style.Line.StartArrow),
            index => Style(style => style with
            {
                Line = style.Line with { StartArrow = arrows[index] },
            })));

        panel.Children.Add(Choice("shape.line.endArrow",
            [.. arrows.Select(arrow => _texts[$"shape.arrow.{Lower(arrow)}"])],
            Array.IndexOf(arrows, Current.Style.Line.EndArrow),
            index => Style(style => style with
            {
                Line = style.Line with { EndArrow = arrows[index] },
            })));

        return panel;
    }

    public Control Effects()
    {
        var panel = Section();

        panel.Children.Add(Check("shape.shadow", Current.Style.Shadow.Enabled,
            value => Style(style => style with { Shadow = style.Shadow with { Enabled = value } })));

        panel.Children.Add(Label("shape.shadow.colour"));

        panel.Children.Add(Colour("shape.shadow.colour", Current.Style.Shadow.ColorHex, Current.Style.Shadow.Opacity,
            (colour, opacity) => Style(style => style with
            {
                Shadow = style.Shadow with { ColorHex = colour, Opacity = opacity },
            })));

        panel.Children.Add(Number("shape.shadow.offsetX", Current.Style.Shadow.OffsetX.ToPoints(), -60, 60,
            value => Style(style => style with
            {
                Shadow = style.Shadow with { OffsetX = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Number("shape.shadow.offsetY", Current.Style.Shadow.OffsetY.ToPoints(), -60, 60,
            value => Style(style => style with
            {
                Shadow = style.Shadow with { OffsetY = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Number("shape.shadow.blur", Current.Style.Shadow.Blur.ToPoints(), 0, 60,
            value => Style(style => style with
            {
                Shadow = style.Shadow with { Blur = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Check("shape.glow", Current.Style.Glow.Enabled,
            value => Style(style => style with { Glow = style.Glow with { Enabled = value } })));

        panel.Children.Add(Label("shape.glow.colour"));

        panel.Children.Add(Colour("shape.glow.colour", Current.Style.Glow.ColorHex, Current.Style.Glow.Opacity,
            (colour, opacity) => Style(style => style with
            {
                Glow = style.Glow with { ColorHex = colour, Opacity = opacity },
            })));

        panel.Children.Add(Number("shape.glow.radius", Current.Style.Glow.Radius.ToPoints(), 0, 60,
            value => Style(style => style with
            {
                Glow = style.Glow with { Radius = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Check("shape.innerShadow", Current.Style.InnerShadow.Enabled,
            value => Style(style => style with { InnerShadow = style.InnerShadow with { Enabled = value } })));

        panel.Children.Add(Label("shape.innerShadow.colour"));

        panel.Children.Add(Colour("shape.innerShadow.colour", Current.Style.InnerShadow.ColorHex, Current.Style.InnerShadow.Opacity,
            (colour, opacity) => Style(style => style with
            {
                InnerShadow = style.InnerShadow with { ColorHex = colour, Opacity = opacity },
            })));

        panel.Children.Add(Number("shape.innerShadow.blur", Current.Style.InnerShadow.Blur.ToPoints(), 0, 60,
            value => Style(style => style with
            {
                InnerShadow = style.InnerShadow with { Blur = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Check("shape.reflection", Current.Style.Reflection.Enabled,
            value => Style(style => style with { Reflection = style.Reflection with { Enabled = value } })));

        panel.Children.Add(Number("shape.reflection.size", Current.Style.Reflection.EndPosition * 100, 1, 100,
            value => Style(style => style with
            {
                Reflection = style.Reflection with { EndPosition = value / 100 },
            })));

        panel.Children.Add(Number("shape.reflection.distance", Current.Style.Reflection.Distance.ToPoints(), 0, 100,
            value => Style(style => style with
            {
                Reflection = style.Reflection with { Distance = Twip.FromPoints(value) },
            })));

        panel.Children.Add(Number("shape.softEdge", Current.Style.SoftEdge.ToPoints(), 0, 40,
            value => Style(style => style with { SoftEdge = Twip.FromPoints(value) })));

        var bevels = Enum.GetValues<BevelStyle>();

        panel.Children.Add(Choice("shape.bevel",
            [.. bevels.Select(bevel => _texts[$"shape.bevel.{Lower(bevel)}"])],
            Array.IndexOf(bevels, Current.Style.Bevel.Style),
            index => Style(style => style with { Bevel = style.Bevel with { Style = bevels[index] } })));

        panel.Children.Add(Number("shape.bevel.depth", Current.Style.Bevel.Depth.ToPoints(), 0, 40,
            value => Style(style => style with
            {
                Bevel = style.Bevel with { Depth = Twip.FromPoints(value) },
            })));

        return panel;
    }

    public Control Text()
    {
        var panel = Section();

        if (withContentFields) panel.Children.Add(TextField("shape.text", Current.Text ?? string.Empty,
            value => Update(shape => shape with { Text = string.IsNullOrWhiteSpace(value) ? null : value })));

        var family = _fonts.Create(Current.Style.Text.Family);
        family.FamilyChanged += (_, value) => In("shape.text.family", () => Style(style => style with { Text = style.Text with { Family = value } }));
        panel.Children.Add(_parts.Field(_texts["shape.text.family"], family));

        panel.Children.Add(Number("shape.text.size", Current.Style.Text.Size, 4, 200,
            value => Style(style => style with { Text = style.Text with { Size = value } })));

        panel.Children.Add(Check("shape.text.bold", Current.Style.Text.Bold,
            value => Style(style => style with { Text = style.Text with { Bold = value } })));

        panel.Children.Add(Check("shape.text.italic", Current.Style.Text.Italic,
            value => Style(style => style with { Text = style.Text with { Italic = value } })));

        panel.Children.Add(Check("shape.text.underline", Current.Style.Text.Underline,
            value => Style(style => style with { Text = style.Text with { Underline = value } })));

        panel.Children.Add(Check("shape.text.automaticColour", Current.Style.Text.AutomaticColor,
            value => Style(style => style with { Text = style.Text with { AutomaticColor = value } })));

        panel.Children.Add(Label("shape.text.colour"));

        panel.Children.Add(Colour("shape.text.colour", Current.Style.Text.ColorHex, 1, (colour, _) =>
            Style(style => style with { Text = style.Text with { ColorHex = colour, AutomaticColor = false } })));

        var horizontal = Enum.GetValues<TextHorizontalPlacement>();

        panel.Children.Add(Choice("shape.text.horizontal",
            [.. horizontal.Select(value => _texts[$"shape.text.horizontal.{Lower(value)}"])],
            Array.IndexOf(horizontal, Current.Style.Text.Horizontal),
            index => Style(style => style with
            {
                Text = style.Text with { Horizontal = horizontal[index] },
            })));

        var vertical = Enum.GetValues<TextVerticalPlacement>();

        panel.Children.Add(Choice("shape.text.vertical",
            [.. vertical.Select(value => _texts[$"shape.text.vertical.{Lower(value)}"])],
            Array.IndexOf(vertical, Current.Style.Text.Vertical),
            index => Style(style => style with
            {
                Text = style.Text with { Vertical = vertical[index] },
            })));

        panel.Children.Add(Check("shape.text.wrap", Current.Style.Text.Wrap,
            value => Style(style => style with { Text = style.Text with { Wrap = value } })));

        var fits = Enum.GetValues<PulseOffice.Text.Rich.TextAutofit>();

        panel.Children.Add(Choice("shape.text.autofit",
            [.. fits.Select(value => _texts[$"shape.text.autofit.{Lower(value)}"])],
            Array.IndexOf(fits, Current.Style.Text.Autofit),
            index => Style(style => style with { Text = style.Text with { Autofit = fits[index] } })));

        panel.Children.Add(Number("shape.text.inset", Current.Style.Text.Inset.ToPoints(), 0, 40,
            value => Style(style => style with
            {
                Text = style.Text with { Inset = Twip.FromPoints(value) },
            })));

        var flows = Enum.GetValues<PulseOffice.Text.Rich.TextFlow>();

        panel.Children.Add(Choice("shape.text.flow",
            [.. flows.Select(value => _texts[$"shape.text.flow.{Lower(value)}"])],
            Array.IndexOf(flows, Current.Style.Text.Layout.Flow),
            index => Style(style => style with
            {
                Text = style.Text with { Layout = style.Text.Layout with { Flow = flows[index] } },
            })));

        panel.Children.Add(Number("shape.text.rotation", Current.Style.Text.RotationDegrees, -359, 359,
            value => Style(style => style with { Text = style.Text with { RotationDegrees = value } })));

        panel.Children.Add(Number("shape.text.columns", Current.Style.Text.Layout.Columns, 1, 16,
            value => Style(style => style with
            {
                Text = style.Text with { Layout = style.Text.Layout with { Columns = (int)Math.Round(value) } },
            })));

        panel.Children.Add(Number("shape.text.columnSpacing", Current.Style.Text.Layout.ColumnSpacing, 0, 144,
            value => Style(style => style with
            {
                Text = style.Text with { Layout = style.Text.Layout with { ColumnSpacing = value } },
            })));

        if (withContentFields) panel.Children.Add(Number("shape.rotation", Current.RotationDegrees, 0, 359,
            value => Update(shape => shape with { RotationDegrees = value })));

        return panel;
    }

    private StackPanel Section() => new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

    private Control Label(string key) => new TextBlock
    {
        Text = _texts[key],
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
        .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0))
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private Control Colour(string field, string colour, double opacity, Action<string, double> change)
    {
        var picker = new ColorPickerView(colour, opacity, _texts, showOpacity: true);

        picker.Changed += (_, _) => In(field, () => change(picker.Value, picker.Strength));
        return picker;
    }

    private Control Choice(string key, IReadOnlyList<string> options, int selected, Action<int> change)
    {
        var box = new ComboBox
        {
            ItemsSource = options,
            SelectedIndex = Math.Max(0, selected),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Trimmed,
        }.Sized(ComboBox.FontSizeProperty, m => m.FontSize);

        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) In(key, () => change(box.SelectedIndex));
        };

        return _parts.Field(_texts[key], box);
    }

    private Control Number(string key, double value, double minimum, double maximum, Action<double> change)
    {
        var box = new NumberBox(
            new NumberEntry(new NumericBounds(minimum, maximum), false, System.Globalization.CultureInfo.CurrentCulture),
            double.IsFinite(value) ? value : minimum);
        Avalonia.Automation.AutomationProperties.SetName(box, _texts[key]);
        box.ValueCommitted += (_, current) => In(key, () => change(current));

        return _parts.Field(_texts[key], box);
    }

    private Control TextField(string key, string value, Action<string> change)
    {
        var box = new TextBox { Text = value }.Sized(TextBox.FontSizeProperty, m => m.FontSize);

        box.TextChanged += (_, _) => In(key, () => change(box.Text ?? string.Empty));
        return _parts.Field(_texts[key], box);
    }

    private Control Check(string key, bool value, Action<bool> change)
    {
        var box = new CheckBox
        {
            Content = _texts[key],
            IsChecked = value,
        }.Sized(CheckBox.FontSizeProperty, m => m.FontSize);

        box.IsCheckedChanged += (_, _) => In(key, () => change(box.IsChecked ?? false));
        return box;
    }

    private static string Lower<T>(T value) where T : notnull
    {
        var text = value.ToString()!;
        return char.ToLowerInvariant(text[0]) + text[1..];
    }
}
