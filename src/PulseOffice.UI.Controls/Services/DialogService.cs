using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Services;

public sealed record DialogOptions
{
    public required string TitleKey { get; init; }

    public IReadOnlyList<object> TitleArguments { get; init; } = [];

    public double PreferredWidth { get; init; } = 520;

    public double PreferredHeight { get; init; } = double.NaN;

    public bool FitsContent { get; init; }

    public bool FillsWindow { get; init; }

 public bool DocksAtStart { get; init; }

    public bool CanCancelWithEscape { get; init; } = true;

    public bool CanCancelWithBackdrop { get; init; }

    public string? AccessibleDescription { get; init; }

    public PulseOffice.Foundation.Modules.ModuleKind? Accent { get; init; }

    public string Headline(PulseOffice.Localization.ITextCatalog? texts)
    {
        var title = texts is null ? TitleKey
            : TitleArguments.Count == 0 ? texts[TitleKey]
            : texts.Format(TitleKey, [.. TitleArguments]);
        return title.TrimEnd('.', '\u2026', ' ');
    }
}

public interface IDialogService
{
    bool IsDialogOpen { get; }

    Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default);

    Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default);

    void Close(object? result);
}

public interface IOpenDialogCount
{
    int OpenDialogCount { get; }
}

public interface IDialogInitialFocus
{
    Avalonia.Input.InputElement? InitialFocus { get; }
}

public interface IDialogSizeHint
{
    double? PreferredWidth { get; }

    double? LeastWidth => null;
}

public interface IDialogContent
{
    event EventHandler<object?>? Completed;

    bool CanClose => true;

    void CloseRefused()
    {
    }

    bool KeepsEscape(object? source) => false;
}
