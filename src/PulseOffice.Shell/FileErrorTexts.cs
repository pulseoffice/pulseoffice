using PulseOffice.Localization;

namespace PulseOffice.Shell;

public enum FileOperation
{
    Open,
    Save,
    Export,
}

public enum FileFailureKind
{
    Other,
    InUse,
    AccessDenied,
    NotFound,
    DiskFull,
    WriteProtected,
}

public interface IFileFailureClassifier
{
    FileFailureKind Classify(Exception exception);
}

public sealed class FileFailureClassifier : IFileFailureClassifier
{
    private const int SharingViolation = 32;
    private const int LockViolation = 33;
    private const int WindowsDiskFull = 112;
    private const int WindowsHandleDiskFull = 39;
    private const int PosixNoSpace = 28;

    public FileFailureKind Classify(Exception exception) => exception switch
    {
        PulseOffice.Platform.WriteProtectedFileException => FileFailureKind.WriteProtected,
        UnauthorizedAccessException => FileFailureKind.AccessDenied,
        FileNotFoundException or DirectoryNotFoundException => FileFailureKind.NotFound,
        IOException io when ErrorCode(io) is SharingViolation or LockViolation => FileFailureKind.InUse,
        IOException io when ErrorCode(io) is WindowsDiskFull or WindowsHandleDiskFull || io.HResult == PosixNoSpace => FileFailureKind.DiskFull,
        _ => FileFailureKind.Other,
    };

    private const uint Win32Facility = 0x80070000;

    private static int ErrorCode(IOException exception) =>
        ((uint)exception.HResult & 0xFFFF0000) == Win32Facility ? exception.HResult & 0xFFFF : -1;
}

public interface IFileErrorTexts
{
    string Describe(Exception exception, string path, FileOperation operation);
}

public sealed class FileErrorTexts(IFileFailureClassifier classifier, ITextCatalog texts) : IFileErrorTexts
{
    public string Describe(Exception exception, string path, FileOperation operation)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var name = Path.GetFileName(path);
        var folder = Path.GetDirectoryName(path) is { Length: > 0 } parent ? parent : path;
        var verb = operation == FileOperation.Open ? "open" : "save";
        return classifier.Classify(exception) switch
        {
            FileFailureKind.InUse => texts.Format($"file.error.{verb}.inUse", name),
            FileFailureKind.AccessDenied => operation == FileOperation.Open
                ? texts.Format("file.error.open.denied", name)
                : texts.Format($"file.error.{(operation == FileOperation.Export ? "export" : "save")}.denied", name, folder),
            FileFailureKind.WriteProtected => texts.Format("file.error.save.protected", name),
            FileFailureKind.NotFound => texts.Format($"file.error.{verb}.notFound", name, folder),
            FileFailureKind.DiskFull => texts.Format("file.error.save.diskFull", name, folder),
            _ => texts.Format($"status.{verb}.failed", exception.Message),
        };
    }
}
