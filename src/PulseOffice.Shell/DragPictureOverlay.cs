using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using PulseOffice.Exchange;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public interface IDragPictureOverlay
{
    void Begin(ExchangePackage package);

    void Move(Visual window, Point position);

    void Hide();

    void End();
}

public interface IDragPictureHost
{
    Canvas DragLayer { get; }
}

public sealed class DragPictureOverlay(PulseOffice.UI.Controls.Services.IEmbeddedObjectPicture objects) : IDragPictureOverlay
{
    private const double MaximumSide = 240;
    private const double Translucency = 0.6;
    private const double PointerGap = 12;
    private const int TextLength = 80;

    private Control? _picture;
    private Bitmap? _bitmap;
    private Canvas? _layer;

    public void Begin(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        End();
        _picture = Picture(package);
    }

    public void Move(Visual window, Point position)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (_picture is null) return;
        var layer = (window as IDragPictureHost)?.DragLayer;
        if (!ReferenceEquals(layer, _layer))
        {
            _layer?.Children.Remove(_picture);
            _layer = layer;
            _layer?.Children.Add(_picture);
        }
        _picture.IsVisible = _layer is not null;
        var place = layer is null ? position : window.TranslatePoint(position, layer) ?? position;
        Canvas.SetLeft(_picture, place.X + PointerGap);
        Canvas.SetTop(_picture, place.Y + PointerGap);
    }

    public void Hide()
    {
        if (_picture is not null) _picture.IsVisible = false;
    }

    public void End()
    {
        if (_picture is not null) _layer?.Children.Remove(_picture);
        _layer = null;
        _picture = null;
        _bitmap?.Dispose();
        _bitmap = null;
    }

    private byte[]? FirstObject(ExchangePackage package) =>
        package.Content is ObjectsContent { Objects: [var first, ..] }
            ? objects.Png(first.Object, first.Size, System.Globalization.CultureInfo.CurrentCulture)
            : null;

    private Control? Picture(ExchangePackage package)
    {
        if ((package.BytesOf(ExchangeFlavor.Png) ?? FirstObject(package)) is { } png)
        {
            try
            {
                using var stream = new MemoryStream(png);
                _bitmap = new Bitmap(stream);
                var scale = Math.Min(1, MaximumSide / Math.Max(1, Math.Max(_bitmap.Size.Width, _bitmap.Size.Height)));
                return new Image
                {
                    Source = _bitmap,
                    Width = _bitmap.Size.Width * scale,
                    Height = _bitmap.Size.Height * scale,
                    Opacity = Translucency,
                    IsHitTestVisible = false,
                    IsVisible = false,
                };
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
            {
                _bitmap = null;
            }
        }
        if (package.TextOf(ExchangeFlavor.Text) is not { Length: > 0 } text) return null;
        var line = text.ReplaceLineEndings(" ").Replace("\uFFFC", string.Empty, StringComparison.Ordinal).Trim();
        if (line.Length == 0) return null;
        if (line.Length > TextLength) line = line[..TextLength] + "…";
        return new Border
        {
            Child = new TextBlock { Text = line, MaxWidth = MaximumSide * 1.5, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis }
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary),
            Padding = new Thickness(6, 3),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Opacity = Translucency,
            IsHitTestVisible = false,
            IsVisible = false,
        }
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }
}
