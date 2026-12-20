using Avalonia.Controls;
using Avalonia.VisualTree;

namespace PulseOffice.UI.Controls;

public sealed class OwnWindowRefresh
{
    private readonly Control _owner;
    private readonly Action _refresh;
    private Window? _window;
    private bool _pending;

    public OwnWindowRefresh(Control owner, Action refresh)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        owner.AttachedToVisualTree += (_, _) => Follow(TopLevel.GetTopLevel(owner) as Window);
        owner.DetachedFromVisualTree += (_, _) => Follow(null);
    }

    public bool Admits => _window is null || _window.IsActive;

    public void Run()
    {
        if (!Admits)
        {
            _pending = true;
            return;
        }
        _pending = false;
        _refresh();
    }

    private void Follow(Window? window)
    {
        if (_window is not null)
        {
            _window.Activated -= OnActivated;
            _window.Closed -= OnClosed;
        }
        _window = window;
        if (_window is not null)
        {
            _window.Activated += OnActivated;
            _window.Closed += OnClosed;
        }
    }

    private void OnClosed(object? sender, EventArgs e) => Follow(null);

    private void OnActivated(object? sender, EventArgs e)
    {
        if (_pending && _owner.IsAttachedToVisualTree()) Run();
    }
}
