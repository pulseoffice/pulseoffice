using System.Diagnostics;
using System.Runtime.InteropServices;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Platform;

public interface IShellOpener
{
    OperationResult<bool> OpenUrl(string url);

    Task<OperationResult<bool>> OpenUrlAsync(string url, CancellationToken ct = default) => Task.FromResult(OpenUrl(url));

    OperationResult<bool> OpenFile(string path);

    Task<OperationResult<bool>> OpenFileAsync(string path, CancellationToken ct = default) => Task.FromResult(OpenFile(path));

    OperationResult<bool> OpenFolder(string path) =>
        OperationResult<bool>.Fail(Diagnostic.Error("OPEN004", "Folders cannot be opened here."));
}

public interface IShellLaunch
{
    OperationResult<bool> Launch(string target);

    Task<OperationResult<bool>> LaunchAsync(string target, CancellationToken ct = default) => Task.FromResult(Launch(target));
}

public sealed class ShellOpener(IShellLaunch launch) : IShellOpener
{
    public OperationResult<bool> OpenUrl(string url)
    {
        ArgumentException.ThrowIfNullOrEmpty(url);

        if (Openable(url) is not { } address)
            return OperationResult<bool>.Fail(Diagnostic.Error("OPEN003", "Only http, https and mailto can be opened."));

        return launch.Launch(Target(address));
    }

    public async Task<OperationResult<bool>> OpenUrlAsync(string url, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(url);

        return Openable(url) is { } address
            ? await launch.LaunchAsync(Target(address), ct).ConfigureAwait(false)
            : OperationResult<bool>.Fail(Diagnostic.Error("OPEN003", "Only http, https and mailto can be opened."));
    }

    private Uri? Openable(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address)
        && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeMailto)
            ? address
            : null;

    private string Target(Uri address) => address.Scheme == Uri.UriSchemeMailto ? SafeMail(address) : address.ToString();

    private string SafeMail(Uri address)
    {
        string[] allowed = ["to", "cc", "bcc", "subject", "body"];
        var kept = address.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => allowed.Contains(pair.Split('=')[0], StringComparer.OrdinalIgnoreCase));
        var query = string.Join('&', kept);
        var recipients = address.OriginalString[(Uri.UriSchemeMailto.Length + 1)..].Split('?')[0];
        return "mailto:" + recipients + (query.Length > 0 ? "?" + query : string.Empty);
    }

    public OperationResult<bool> OpenFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var fullPath = Path.GetFullPath(path);

        return File.Exists(fullPath)
            ? launch.Launch(fullPath)
            : OperationResult<bool>.Fail(Diagnostic.Error("OPEN002", "The file does not exist."));
    }

    public async Task<OperationResult<bool>> OpenFileAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var fullPath = Path.GetFullPath(path);

        return File.Exists(fullPath)
            ? await launch.LaunchAsync(fullPath, ct).ConfigureAwait(false)
            : OperationResult<bool>.Fail(Diagnostic.Error("OPEN002", "The file does not exist."));
    }

    public OperationResult<bool> OpenFolder(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var fullPath = Path.GetFullPath(path);

        return Directory.Exists(fullPath)
            ? launch.Launch(fullPath)
            : OperationResult<bool>.Fail(Diagnostic.Error("OPEN005", "The folder does not exist."));
    }

}

public sealed class SystemShellLaunch(string? opener = null, TimeSpan? patience = null) : IShellLaunch
{
    private static readonly TimeSpan DefaultPatience = TimeSpan.FromSeconds(5);

    private string Opener => opener ?? (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "open" : "xdg-open");

    private bool UsesShellVerb => opener is null && RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public OperationResult<bool> Launch(string target)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);

        try
        {
            using var process = Start(target);
            return process is null && !UsesShellVerb ? NotStarted(Opener) : OperationResult<bool>.Ok(true);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            return NotStarted(ex.Message);
        }
    }

    public async Task<OperationResult<bool>> LaunchAsync(string target, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);

        if (UsesShellVerb) return Launch(target);

        try
        {
            using var process = Start(target);
            if (process is null) return NotStarted(Opener);

            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct);
            waiting.CancelAfter(patience ?? DefaultPatience);
            await process.WaitForExitAsync(waiting.Token).ConfigureAwait(false);

            return process.ExitCode == 0
                ? OperationResult<bool>.Ok(true)
                : OperationResult<bool>.Fail(Diagnostic.Error("OPEN006", $"{Opener} exited with {process.ExitCode}").With(Opener, process.ExitCode));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return OperationResult<bool>.Ok(true);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            return NotStarted(ex.Message);
        }
    }

    private Process? Start(string target)
    {
        if (UsesShellVerb) return Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

        var info = new ProcessStartInfo(Opener) { UseShellExecute = false, CreateNoWindow = true };
        info.ArgumentList.Add(target);
        return Process.Start(info);
    }

    private static OperationResult<bool> NotStarted(string reason) =>
        OperationResult<bool>.Fail(Diagnostic.Error("OPEN001", reason).With(reason));
}
