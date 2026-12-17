using Avalonia.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Panels;

public interface IFlowModals
{
    Task<T?> ShowAsync<T>(IDialogContent content, string titleKey, CancellationToken ct) where T : class;
}

public sealed class FlowModals(IDialogService dialogs) : IFlowModals
{
    public const double FlowWidth = 760;

    public const double FlowHeight = 720;

    public Task<T?> ShowAsync<T>(IDialogContent content, string titleKey, CancellationToken ct) where T : class
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content is not Control control) throw new ArgumentException("Dialog content must be a control.", nameof(content));
        return dialogs.ShowAsync<T>(control, new DialogOptions { TitleKey = titleKey, PreferredWidth = FlowWidth, PreferredHeight = FlowHeight }, ct);
    }
}
