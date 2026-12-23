using PulseOffice.Foundation.Modules;

namespace PulseOffice.UI.Controls.Services;

public interface IDialogAccentSource
{
    ModuleKind? AccentModule { get; }

    event EventHandler? AccentModuleChanged;
}
