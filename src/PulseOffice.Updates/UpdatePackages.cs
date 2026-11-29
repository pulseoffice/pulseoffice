using System.Runtime.InteropServices;
using PulseOffice.Platform;

namespace PulseOffice.Updates;

public sealed record UpdatePackage(ReleaseAsset Asset, ReleaseAsset Checksums, ReleaseAsset? Signature);

public interface IUpdatePackageChoice
{
    string? PackageName(ReleaseVersion version);

    UpdatePackage? Choose(ReleaseInfo release);
}

public sealed class UpdatePackageChoice(IHostSystem host) : IUpdatePackageChoice
{
    public const string ChecksumsName = "SHA256SUMS";
    public const string SignatureName = "SHA256SUMS.sig";
    private const string Product = "PulseOffice";

    public string? PackageName(ReleaseVersion version)
    {
        var architecture = host.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X64 => "x64",
            _ => null,
        };
        if (architecture is null) return null;

        return host.Kind switch
        {
            HostSystemKind.MacOS => $"{Product}-{version}-macos-{architecture}.dmg",
            HostSystemKind.Windows => $"{Product}-{version}-windows-{architecture}-setup.exe",
            HostSystemKind.Linux => $"{Product}-{version}-{LinuxArchitecture(architecture)}.AppImage",
            _ => null,
        };
    }

    private IEnumerable<string> PackageNames(ReleaseVersion version)
    {
        if (PackageName(version) is not { } name) yield break;
        yield return name;
        if (host.Kind == HostSystemKind.Linux)
            yield return name.Replace($"{Product}-{version}-", $"{Product}-{version}-linux-", StringComparison.Ordinal);
    }

    private static string LinuxArchitecture(string architecture) => architecture == "arm64" ? "aarch64" : "x86_64";

    public UpdatePackage? Choose(ReleaseInfo release)
    {
        ArgumentNullException.ThrowIfNull(release);
        var asset = PackageNames(release.Version).Select(release.Asset).FirstOrDefault(found => found is not null);
        if (asset is null || release.Asset(ChecksumsName) is not { } checksums) return null;
        return new UpdatePackage(asset, checksums, release.Asset(SignatureName));
    }
}
