using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum FileWriteBlock
{
    None,
    NotWritable,
    FolderNotWritable,
    InUse,
}

public interface IFileWriteAccess
{
    FileWriteBlock Blocker(string path);
}

public sealed class FileWriteAccess(IFileFailureClassifier failures) : IFileWriteAccess
{
    private readonly CanonicalPaths _canonical = new();

    public FileWriteBlock Blocker(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return FileWriteBlock.NotWritable;
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return failures.Classify(ex) == FileFailureKind.InUse ? FileWriteBlock.InUse : FileWriteBlock.NotWritable;
        }

        return FolderRefuses(path) ? FileWriteBlock.FolderNotWritable : FileWriteBlock.None;
    }

    private bool FolderRefuses(string path)
    {
        if (Path.GetDirectoryName(_canonical.Of(path)) is not { Length: > 0 } folder) return false;
        try
        {
            using var probe = new FileStream(Path.Combine(folder, $".pulseoffice-{Guid.NewGuid():N}"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return failures.Classify(ex) is FileFailureKind.AccessDenied or FileFailureKind.ReadOnlyVolume;
        }
    }
}

public interface IReadOnlyOnOpen
{
    void Apply(OpenDocument document);
}

public sealed class ReadOnlyOnOpen(
    IDocumentSharing sharing,
    IFileWriteAccess access,
    IStatusBarService status,
    ILockHolderTexts holders,
    ITextCatalog texts) : IReadOnlyOnOpen
{
    public void Apply(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Path is not { Length: > 0 } path || !File.Exists(path)) return;

        var name = Path.GetFileName(path);

        if (sharing.Holder(path) is { IsMine: false } holder)
        {
            document.IsReadOnly = true;
            status.Report(holders.OpenedReadOnly(name, holder), NotificationSeverity.Warning);
            return;
        }

        var blocker = access.Blocker(path);
        if (blocker == FileWriteBlock.None) return;

        document.IsReadOnly = true;
        status.Report(texts.Format(blocker switch
        {
            FileWriteBlock.InUse => "status.open.inUseReadOnly",
            FileWriteBlock.FolderNotWritable => "status.open.readOnlyFolder",
            _ => "status.open.readOnlyFile",
        }, name), NotificationSeverity.Warning);
    }
}
