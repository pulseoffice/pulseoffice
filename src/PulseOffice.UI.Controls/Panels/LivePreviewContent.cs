using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Panels;

public interface ILivePreviewContent : IDialogContent
{
    event EventHandler? PreviewChanged;

    object? PreviewResult();
}
