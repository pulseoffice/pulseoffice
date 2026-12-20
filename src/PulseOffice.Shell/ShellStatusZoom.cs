using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Shell.Surfaces;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Zoom;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

internal sealed class ShellStatusZoom
{
    private readonly IStatusZoomSource _source;
    private readonly CommandSurfaceFactory _surfaces;
    private readonly Func<CommandContext> _context;
    private readonly StatusZoomButton _button;
    private readonly StatusZoomSlider _slider;

    public ShellStatusZoom(IStatusZoomSource source, CommandSurfaceFactory surfaces, Func<CommandContext> context, IIconCatalog icons, ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        _source = source;
        _surfaces = surfaces;
        _context = context;
        _button = new StatusZoomButton(icons, texts["zoom.title"], metrics);
        _button.Click += (_, _) => Execute(null);
        _slider = new StatusZoomSlider(texts, metrics);
        _slider.ZoomRequested += (_, percent) =>
        {
            Execute(percent);
            Show(_context());
        };
        View = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { _slider, _button } };
    }

    public Control View { get; }

    public void Hide()
    {
        _button.Show(null);
        _slider.Show(null, 0, 0);
    }

    public void Show(CommandContext context)
    {
        var percent = _source.Percent(context);
        var (minimum, maximum) = _source.Range(context);
        _button.Show(percent);
        _slider.Show(percent, minimum, maximum);
    }

    private void Execute(double? percent)
    {
        var context = _context();
        if (_source.Command(context) is not { } command) return;
        _surfaces.Execute(command, percent is { } value ? context with { Argument = value } : context);
    }
}
