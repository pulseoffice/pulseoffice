using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum FileWriteBlock
{
    None,
    NotWritable,
    InUse,
}

public interface IFileWriteAccess
{
    FileWriteBlock Blocker(string path);
}

public sealed class FileWriteAccess(IFileFailureClassifier failures) : IFileWriteAccess
{
    public FileWriteBlock Blocker(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return FileWriteBlock.NotWritable;
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            return FileWriteBlock.None;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return failures.Classify(ex) == FileFailureKind.InUse ? FileWriteBlock.InUse : FileWriteBlock.NotWritable;
        }
    }
}

public sealed class ReadOnlyOnOpen(
    IDocumentWorkspace workspace,
    IDocumentSharing sharing,
    IFileWriteAccess access,
    IStatusBarService status,
    ITextCatalog texts)
{
    private bool _started;

    public void Start()
    {
        if (_started) return;
        _started = true;

        workspace.DocumentOpened += (_, document) => Apply(document);
    }

    public void Apply(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Path is not { Length: > 0 } path || !File.Exists(path)) return;

        var name = Path.GetFileName(path);

        if (sharing.Holder(path) is { IsMine: false } holder)
        {
            document.IsReadOnly = true;
            status.Report(texts.Format("status.open.heldByOther", name, holder.User, holder.Machine), NotificationSeverity.Warning);
            return;
        }

        var blocker = access.Blocker(path);
        if (blocker == FileWriteBlock.None) return;

        document.IsReadOnly = true;
        status.Report(texts.Format(blocker == FileWriteBlock.InUse ? "status.open.inUseReadOnly" : "status.open.readOnlyFile", name), NotificationSeverity.Warning);
    }
}
