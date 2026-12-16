using Avalonia.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Panels;

public sealed class LivePreviewForm : UserControl, ILivePreviewContent, IDialogFooterOwner
{
    public LivePreviewForm(FormPromptView form)
    {
        Form = form ?? throw new ArgumentNullException(nameof(form));
        Form.ValuesChanged += (_, _) => PreviewChanged?.Invoke(this, EventArgs.Empty);
        Form.Completed += (_, value) => Completed?.Invoke(this, value);
        AttachedToVisualTree += (_, _) => PreviewChanged?.Invoke(this, EventArgs.Empty);
        Content = form;
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public FormPromptView Form { get; }

    public Control? Footer => Form.Footer;

    public object? PreviewResult() => new Dictionary<string, object>(Form.Values);
}
