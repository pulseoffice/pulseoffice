using Avalonia.Controls;
using PulseOffice.UI.Controls.References;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public sealed class FocusedDialogs : IDialogService, IDialogCollapse, IOpenDialogCount
{
    private readonly IShellWindowFocus _focus;
    private readonly IForegroundDialogs _foreground;
    private readonly HashSet<IDialogCollapse> _listened = new(ReferenceEqualityComparer.Instance);

    public FocusedDialogs(IShellWindowFocus focus, IForegroundDialogs foreground)
    {
        _focus = focus ?? throw new ArgumentNullException(nameof(focus));
        _foreground = foreground ?? throw new ArgumentNullException(nameof(foreground));
        foreach (var scope in focus.Scopes) Listen(scope.DialogCollapse);
        focus.Entered += (_, scope) => Listen(scope.DialogCollapse);
        focus.Left += (_, scope) =>
        {
            if (_listened.Remove(scope.DialogCollapse)) scope.DialogCollapse.CollapsedChanged -= OnCollapsedChanged;
        };
    }

    private IDialogService Target => _foreground.Current ?? _focus.Current.Dialogs;

    public bool IsDialogOpen => _foreground.IsDialogOpen || _focus.Scopes.Any(scope => scope.Dialogs.IsDialogOpen);

    public int OpenDialogCount =>
        _foreground.OpenDialogCount + _focus.Scopes.Sum(scope => OpenIn(scope.Dialogs));

    private static int OpenIn(IDialogService dialogs) =>
        dialogs is IOpenDialogCount counted ? counted.OpenDialogCount : dialogs.IsDialogOpen ? 1 : 0;

    public bool IsCollapsed => _focus.Current.DialogCollapse.IsCollapsed;

    public string? TopDialogTitle => _focus.Current.DialogCollapse.TopDialogTitle;

    public event EventHandler? CollapsedChanged;

    public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
        Target.ShowAsync<TResult>(content, options, ct);

    public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) =>
        Target.ShowAsync(content, options, ct);

    public void Close(object? result)
    {
        var target = Target.IsDialogOpen
            ? Target
            : _focus.Scopes.Select(scope => scope.Dialogs).FirstOrDefault(dialogs => dialogs.IsDialogOpen);
        target?.Close(result);
    }

    public IDisposable Collapse(Control bar, Action interrupted) => _focus.Current.DialogCollapse.Collapse(bar, interrupted);

    private void Listen(IDialogCollapse collapse)
    {
        if (_listened.Add(collapse)) collapse.CollapsedChanged += OnCollapsedChanged;
    }

    private void OnCollapsedChanged(object? sender, EventArgs e) => CollapsedChanged?.Invoke(this, e);
}
