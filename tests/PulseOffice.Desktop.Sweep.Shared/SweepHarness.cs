using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

internal sealed class NoFileDialogs : IFileDialogService
{
    public int Asked { get; private set; }

    public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) => Cancel();

    public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) => Cancel();

    public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) => Cancel();

    public Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
    {
        Asked++;
        return Task.FromResult<IReadOnlyList<ChosenFile>>([]);
    }

    private Task<ChosenFile?> Cancel()
    {
        Asked++;
        return Task.FromResult<ChosenFile?>(null);
    }
}

internal sealed class NoPrinters : IPrintServiceProvider, IPrintService
{
    public IPrintService Current => this;

    public IPrinterSettings Settings { get; } = new UnavailablePrinterSettings();

    public PrintCapabilities Capabilities => new(false, false, false, false, false);

    public Task<IReadOnlyList<Printer>> PrintersAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Printer>>([]);

    public Task<OperationResult<bool>> PrintAsync(PrintRequest request, CancellationToken ct = default) =>
        Task.FromResult(OperationResult<bool>.Fail(Diagnostic.Error("TEST001", "No printer in the sweep.")));
}

internal sealed class NoShell : IShellOpener
{
    public OperationResult<bool> OpenUrl(string url) => OperationResult<bool>.Fail(Diagnostic.Error("TEST002", "No browser in the sweep."));

    public OperationResult<bool> OpenFile(string path) => OperationResult<bool>.Fail(Diagnostic.Error("TEST002", "No viewer in the sweep."));
}

internal sealed class NoMail : IMailComposerProvider, IFileSharingProvider
{
    IMailComposer IMailComposerProvider.Current => new UnavailableMailComposer();

    IFileSharing IFileSharingProvider.Current => new UnavailableFileSharing();
}

internal sealed class NoScanner : IScannerServiceProvider
{
    public IScannerService Current => new UnavailableScannerService("sweep");
}

internal sealed class NoVault : ISecretVaultProvider
{
    public ISecretVault Current { get; } = new SessionSecretVault();
}

internal sealed class NoQuit : IQuitTarget
{
    public void Quit()
    {
    }
}

internal sealed class NoUpdates : PulseOffice.Updates.IUpdateService
{
    public bool AutomaticCheckIsDue => false;

    public PulseOffice.Updates.StagedUpdateOutcome? TakeStagedOutcome() => null;

    public Uri ReleasesPage { get; } = new("https://example.invalid/releases");

    public Task<PulseOffice.Updates.UpdateCheck> CheckAsync(CancellationToken ct) =>
        Task.FromResult(new PulseOffice.Updates.UpdateCheck(PulseOffice.Updates.UpdateCheckKind.UpToDate));

    public bool IsSkipped(PulseOffice.Updates.ReleaseVersion version) => false;

    public void Skip(PulseOffice.Updates.ReleaseVersion version)
    {
    }

    public Task<PulseOffice.Updates.VerifiedPackage> DownloadAsync(PulseOffice.Updates.UpdateCheck check, IProgress<double>? progress, CancellationToken ct) =>
        throw new InvalidOperationException("The sweep never downloads updates.");

    public Task InstallAfterExitAsync(PulseOffice.Updates.VerifiedPackage package, CancellationToken ct) =>
        throw new InvalidOperationException("The sweep never installs updates.");
}
internal sealed class SweepHost
{
    public NoFileDialogs FileDialogs { get; } = new();

    public ServiceCollection Register()
    {
        var services = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable());
        services.AddSingleton<IInterfaceFontFallbacks>(HeadlessDesktopApp.FontFallbacks);
        services.AddSingleton<IFileDialogService>(FileDialogs);
        services.AddSingleton<IPrintServiceProvider>(new NoPrinters());
        services.AddSingleton<IShellOpener>(new NoShell());
        var mail = new NoMail();
        services.AddSingleton<IMailComposerProvider>(mail);
        services.AddSingleton<IFileSharingProvider>(mail);
        services.AddSingleton<IScannerServiceProvider>(new NoScanner());
        services.AddSingleton<ISecretVaultProvider>(new NoVault());
        services.AddSingleton<IQuitTarget>(new NoQuit());
        services.AddSingleton<PulseOffice.Updates.IUpdateService>(new NoUpdates());
        return services;
    }
}
