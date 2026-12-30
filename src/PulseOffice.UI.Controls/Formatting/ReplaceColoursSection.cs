using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Foundation.Colors;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ReplaceColoursSection : UserControl
{
    private readonly IFormatTarget _target;
    private readonly PictureFormatServices _services;
    private readonly RasterImageObject? _original;
    private readonly Bitmap? _bitmap;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform, MaxHeight = 140 };
    private readonly ToggleButton _eyedropper;
    private readonly StackPanel _rows;
    private readonly List<ColourRow> _rules = [];
    private readonly ReplaceColoursMemory _memory;
    private ColourRow? _active;
    private bool _restoring;

    public ReplaceColoursSection(IFormatTarget target, PictureFormatServices services, ReplaceColoursMemory? memory = null)
    {
        _target = target;
        _services = services;
        _memory = memory ?? new ReplaceColoursMemory();
        var remembered = _memory.Recall(target);
        _original = remembered?.Original ?? target.Content as RasterImageObject;
        _bitmap = _original is null ? null : services.Pixels.Decode(_original.Data.ToArray());
        _preview.Source = _bitmap;
        Avalonia.Automation.AutomationProperties.SetName(_preview, services.Texts["format.section.replaceColours"]);
        _preview.PointerPressed += (_, e) =>
        {
            if (_eyedropper!.IsChecked == true && services.Screen is null && e.GetCurrentPoint(_preview).Properties.IsLeftButtonPressed) Pick(e.GetPosition(_preview));
        };

        _eyedropper = new ToggleButton { Content = new TextBlock { Text = services.Texts["format.colours.eyedropper"], TextWrapping = Avalonia.Media.TextWrapping.Wrap, TextAlignment = Avalonia.Media.TextAlignment.Center } }.Sized(ToggleButton.FontSizeProperty, m => m.FontSize);
        Avalonia.Automation.AutomationProperties.SetName(_eyedropper, services.Texts["format.colours.eyedropper"]);
        _eyedropper.IsCheckedChanged += (_, _) => _ = Eyedrop();

        _rows = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        var parts = new DialogParts(null);
        Content = new StackPanel
        {
            Children =
            {
                new Border { Child = _preview, BorderThickness = new Thickness(1), ClipToBounds = true }
                    .Themed(Border.BorderBrushProperty, Palette.Keys.Border)
                    .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken),
                _eyedropper,
                new TextBlock { Text = services.Texts["format.colours.hint"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                _rows,
                parts.Quiet(services.Texts["format.colours.add"], null, () => Add()),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (remembered is { Entries.Count: > 0 })
        {
            _restoring = true;
            foreach (var entry in remembered.Entries) AddRow().Restore(entry);
            _restoring = false;
        }
        else Add();
    }

    public IReadOnlyList<ColorReplacementRule> Rules => [.. _rules.Select(row => row.Rule()).OfType<ColorReplacementRule>()];

    public int RowCount => _rules.Count;

    public IReadOnlyList<string> Sources => [.. _rules.Select(row => row.Source)];

    public void Add() => AddRow();

    private ColourRow AddRow()
    {
        var row = new ColourRow(this);
        _rules.Add(row);
        _rows.Children.Add(row.View);
        _active = row;
        return row;
    }

    public void PickColour(uint colour)
    {
        if (_active is null) Add();
        _active!.SetSource(colour);
    }

    private void Remove(ColourRow row)
    {
        _rules.Remove(row);
        _rows.Children.Remove(row.View);
        if (ReferenceEquals(_active, row)) _active = _rules.LastOrDefault();
        Apply();
    }

    private void Apply()
    {
        if (_restoring || _original is not { } original) return;
        var rules = Rules;
        var entries = _rules.Select(row => row.Entry()).ToList();
        _target.ChangeContent("replaceColours", content =>
        {
            if (content is not RasterImageObject image) return content;
            var changed = rules.Count == 0 ? image with { Data = original.Data, MediaType = original.MediaType }
                : _services.Recolor.Apply(original, rules) is { } result ? image with { Data = result.Image.Data, MediaType = result.Image.MediaType } : image;
            _memory.Remember(_target.Identity, original, changed.Data, entries);
            return changed;
        });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_eyedropper.IsChecked == true) _services.Screen?.Cancel();
        base.OnDetachedFromVisualTree(e);
    }

    private async Task Eyedrop()
    {
        if (_services.Screen is not { } screen)
        {
            _preview.Cursor = new Cursor(_eyedropper.IsChecked == true ? StandardCursorType.Cross : StandardCursorType.Arrow);
            return;
        }
        if (_eyedropper.IsChecked != true)
        {
            screen.Cancel();
            return;
        }
        var colour = await screen.PickAsync(this, (source, point) => ReferenceEquals(source, _preview) ? Sample(point) : null, _eyedropper).ConfigureAwait(true);
        if (colour is { } picked) PickColour(picked);
        _eyedropper.IsChecked = false;
    }

    private void Pick(Point point)
    {
        if (Sample(point) is not { } colour) return;
        PickColour(colour);
        _eyedropper.IsChecked = false;
    }

    private uint? Sample(Point point)
    {
        if (_bitmap is null || _preview.Bounds.Width <= 0) return null;
        var size = _bitmap.Size;
        var scale = Math.Min(_preview.Bounds.Width / size.Width, _preview.Bounds.Height / size.Height);
        var x = (int)((point.X - (_preview.Bounds.Width - size.Width * scale) / 2) / scale * _bitmap.PixelSize.Width / size.Width);
        var y = (int)((point.Y - (_preview.Bounds.Height - size.Height * scale) / 2) / scale * _bitmap.PixelSize.Height / size.Height);
        if (x < 0 || y < 0 || x >= _bitmap.PixelSize.Width || y >= _bitmap.PixelSize.Height) return null;
        var image = _services.Pixels.Read(_bitmap);
        var offset = (y * image.Width + x) * 4;
        return (uint)(image.Pixels[offset + 2] << 16 | image.Pixels[offset + 1] << 8 | image.Pixels[offset]);
    }

    private sealed class ColourRow
    {
        private readonly ColorFieldControl _source;
        private readonly ColorFieldControl _replacement;
        private readonly NumberBox _tolerance;
        private readonly CheckBox _transparent;

        public ColourRow(ReplaceColoursSection owner)
        {
            var texts = owner._services.Texts;
            _source = new ColorFieldControl(string.Empty, allowNone: true, texts);
            _replacement = new ColorFieldControl("#FFFFFF", allowNone: false, texts);
            _tolerance = new NumberBox(new NumberEntry(new NumericBounds(0, 100), false, System.Globalization.CultureInfo.CurrentCulture), 10, new PulseOffice.UI.Controls.Fields.MeasureUnits(texts).Caption("%"), 72);
            _transparent = new CheckBox { Content = texts["colorReplacer.transparent"] }.Sized(CheckBox.FontSizeProperty, m => m.FontSizeSmall);
            Avalonia.Automation.AutomationProperties.SetName(_source, texts["format.colours.source"]);
            Avalonia.Automation.AutomationProperties.SetName(_replacement, texts["format.colours.target"]);
            Avalonia.Automation.AutomationProperties.SetName(_tolerance, texts["colorReplacer.tolerance"]);
            _source.Changed += (_, _) => owner.Apply();
            _replacement.Changed += (_, _) => owner.Apply();
            _tolerance.ValueCommitted += (_, _) => owner.Apply();
            _transparent.IsCheckedChanged += (_, _) =>
            {
                _replacement.IsEnabled = _transparent.IsChecked != true;
                owner.Apply();
            };
            var parts = new DialogParts(null);
            var remove = parts.Quiet(texts["format.colours.remove"], null, () => owner.Remove(this));
            var grid = new StackPanel
            {
                Children =
                {
                    parts.Field(texts["format.colours.source"], _source),
                    parts.Field(texts["colorReplacer.tolerance"], _tolerance),
                    parts.Field(texts["format.colours.target"], _replacement),
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { _transparent, remove } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
                },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
            View = new Border { Child = grid, BorderThickness = new Thickness(1) }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall))
                .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
            View.GotFocus += (_, _) => owner._active = this;
            View.PointerPressed += (_, _) => owner._active = this;
        }

        public Control View { get; }

        public void SetSource(uint colour) => _source.Select(new ArgbColor(colour).ToHashedHex());

        public string Source => _source.Value;

        public ReplaceColoursMemory.Entry Entry() => new(_source.Value, _tolerance.Value, _replacement.Value, _transparent.IsChecked == true);

        public void Restore(ReplaceColoursMemory.Entry entry)
        {
            _source.Select(entry.Source);
            _tolerance.Value = entry.Tolerance;
            _replacement.Select(entry.Replacement);
            _transparent.IsChecked = entry.Transparent;
        }

        public ColorReplacementRule? Rule() =>
            ArgbColor.FromRgbHex(_source.Value?.Trim())?.Rgb is { } source
                ? new ColorReplacementRule(source, Math.Clamp(_tolerance.Value, 0, 100) / 100,
                    _transparent.IsChecked == true ? null : ArgbColor.FromRgbHex(_replacement.Value?.Trim())?.Rgb ?? 0xFFFFFF)
                : null;
    }
}
