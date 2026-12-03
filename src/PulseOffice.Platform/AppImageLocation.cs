namespace PulseOffice.Platform;

public interface IAppImageLocation
{
    string? Current { get; }
}

public sealed class EnvironmentAppImageLocation(IEnvironmentVariables environment) : IAppImageLocation
{
    public string? Current
    {
        get
        {
            var path = environment.Get("APPIMAGE");
            return path is { Length: > 0 } && File.Exists(path) ? Path.GetFullPath(path) : null;
        }
    }
}
