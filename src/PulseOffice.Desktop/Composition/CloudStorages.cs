using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Platform;
using PulseOffice.Remote;
using PulseOffice.Remote.Cloud;

namespace PulseOffice.Desktop.Composition;

public sealed class CloudStorages
{
    private readonly IServiceProvider _services;
    private readonly Lazy<IRemoteSignIn> _sessions;

    public CloudStorages(IServiceProvider services, string applicationsFile)
    {
        _services = services;
        _sessions = new(() => CreateSessions(applicationsFile));
    }

    public IRemoteSignIn SignIn() => new DeferredRemoteSignIn(protocol => protocol.NeedsSignIn(), () => _sessions.Value);

    public IRemoteStorage Storage(RemoteProtocol protocol) => new DeferredRemoteStorage(protocol, () => Create(protocol));

    private IRemoteStorage Create(RemoteProtocol protocol) => protocol switch
    {
        RemoteProtocol.OneDrive => new OneDriveStorage(Http, Sessions(), new OneDriveReader()),
        RemoteProtocol.Dropbox => new DropboxStorage(Http, Sessions(), new DropboxReader()),
        RemoteProtocol.GoogleDrive => new GoogleDriveStorage(Http, Sessions(), new GoogleDriveReader()),
        RemoteProtocol.ICloudDrive => new ICloudDriveStorage(_services.GetRequiredService<ISyncedFolderLocator>(), _services.GetRequiredService<IHostSystem>()),
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, null),
    };

    private HttpClient Http => _services.GetRequiredService<HttpClient>();

    private ICloudSessions Sessions() => (ICloudSessions)_sessions.Value;

    private IRemoteSignIn CreateSessions(string applicationsFile)
    {
        var clock = _services.GetRequiredService<TimeProvider>();
        return new CloudSessions(
            new CloudApplications(applicationsFile),
            new OAuthFlow(Http, _services.GetRequiredService<IShellOpener>(), new LoopbackListener(), new ProofKeys(), clock),
            _services.GetRequiredService<ISecretVaultProvider>(),
            clock);
    }
}
