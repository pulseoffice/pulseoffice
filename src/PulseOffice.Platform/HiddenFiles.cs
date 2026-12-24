namespace PulseOffice.Platform;

public interface IHiddenFiles
{
    void Hide(string path);
}

public sealed class HiddenFiles : IHiddenFiles
{
    public void Hide(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (OperatingSystem.IsWindows()) File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
    }
}
