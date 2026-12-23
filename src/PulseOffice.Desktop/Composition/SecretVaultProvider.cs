using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.Platform.MacOS;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class SecretVaultProvider(IPlatformChoice platform, IHostSystem host, IExternalProcess processes, IExecutableResolver executables) : ISecretVaultProvider
{
    private ISecretVault? _vault;

    public ISecretVault Current => _vault ??= Select();

    private ISecretVault Select()
    {
        var vault = platform.Pick<ISecretVault>(
            () => new KeychainSecretVault(processes, executables),
            CredentialManager,
            () => new SecretToolVault(processes, executables));

        return vault.IsAvailable ? vault : new SessionSecretVault();
    }

    private ISecretVault CredentialManager() => host.IsWindows ? new CredentialManagerVault() : new SessionSecretVault();
}
