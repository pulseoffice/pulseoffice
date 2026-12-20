using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class DialogHostFactory(IIconCatalog icons, ITextCatalog texts, IServiceProvider provider) : IDialogHostFactory
{
    public DialogHost Create()
    {
        var host = new DialogHost();
        host.Use(icons, texts);
        host.AdmitResultsThrough(provider.GetService<IDialogResultAdmission>);
        if (provider.GetService<PulseOffice.UI.Theming.IAccentService>() is { } accents) host.UseAccents(accents);
        return host;
    }
}

public sealed class ShellWindowFactory(
    IServiceProvider provider,
    IDialogHostFactory dialogs,
    ITextCatalog texts,
    IIconCatalog icons,
    IShellWindowWiring wiring,
    WindowPlacementCoordinator placements,
    Func<IShellWindowHost> host) : IShellWindowFactory
{
    public IShellWindowHandle Create()
    {
        var workspace = new DocumentWorkspace();
        var window = ActivatorUtilities.CreateInstance<ShellWindow>(
            provider, workspace, dialogs.Create(), new SidePanelView(texts, icons));
        wiring.Attach(window);
        placements.AttachTornOff(window, host().Focused as Avalonia.Controls.Window);
        window.UpdateForContext(workspace.Context);
        return window;
    }
}
