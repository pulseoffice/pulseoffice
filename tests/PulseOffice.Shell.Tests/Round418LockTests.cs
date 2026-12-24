using System.Buffers.Binary;
using System.Text;
using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Identity;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round418LockTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-lock-418-").FullName;
    private readonly DocumentWorkspace _workspace = new();
    private readonly NotificationCenter _notifications = new(TimeProvider.System);
    private readonly NotificationHistory _history = new(TimeProvider.System);
    private readonly HashSet<int> _running = [1];

    public void Dispose()
    {
        _notifications.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class Ownership(int process, ISet<int> running) : IRecoveryOwnership
    {
        public RecoveryOwner Current { get; } = new(process, DateTimeOffset.UnixEpoch);

        public bool IsAlive(RecoveryOwner owner) => running.Contains(owner.ProcessId);
    }

    private sealed class User(string name) : IUserIdentity
    {
        public string Name => name;

        public string Initials => name[..1];
    }

    private sealed class NoTemporaryFiles : ITemporaryFiles
    {
        public string NewFolder(string prefix) => throw new NotSupportedException();
    }

    private FileDocumentSharing Sharing(int process = 1, string user = "Ada")
    {
        var locks = new SharingLockFile(new Ownership(process, _running));
        return new FileDocumentSharing(locks, new OfficeOwnerFile(new OfficeOwnerNames(), new OwnerFileFormat(new CodePages()), locks, new User(user), new HiddenFiles()));
    }

    private DocumentLocks Locks(IDocumentSharing? sharing = null)
    {
        var texts = new FakeTextCatalog();
        var status = new StatusBarService(TimeProvider.System, _notifications, _history);
        var used = sharing ?? Sharing();
        var locks = new DocumentLocks(_workspace, used,
            new ReadOnlyOnOpen(used, new FileWriteAccess(new FileFailureClassifier()), status, new LockHolderTexts(texts), texts),
            new NoTemporaryFiles(), new RuntimeHostSystem(), NullLogger<DocumentLocks>.Instance);
        locks.Start();
        return locks;
    }

    private string NewFile(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    private static OpenDocument Saved(string path)
    {
        var document = new OpenDocument(ModuleKind.Documents, Path.GetFileName(path), new Panel(), new UndoStack());
        document.MarkSaved(path, Path.GetFileName(path));
        return document;
    }

    private IReadOnlyList<string> Markers() =>
        [.. Directory.EnumerateFiles(_folder).Select(path => Path.GetFileName(path)!).Where(name => name.StartsWith(".~", StringComparison.Ordinal) || name.StartsWith("~$", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    [Fact]
    public void Opening_for_editing_takes_both_locks_and_closing_the_last_window_leaves_nothing()
    {
        Locks();
        var document = Saved(NewFile("Document.docx"));
        _workspace.Open(document);
        Assert.Equal([".~lock.Document.docx#", "~$cument.docx"], Markers());

        var second = document.CreateWindow(new Panel(), "second");
        _workspace.Open(second);
        _workspace.Close(document);
        Assert.Equal(2, Markers().Count);

        _workspace.Close(second);
        Assert.Empty(Markers());
    }

    [Fact]
    public void Save_as_moves_the_locks_read_only_gives_them_back_and_exit_releases_all()
    {
        var locks = Locks();
        var document = Saved(NewFile("alpha.xlsx"));
        _workspace.Open(document);
        document.MarkSaved(NewFile("beta.xlsx"), "beta.xlsx");
        Assert.Equal([".~lock.beta.xlsx#", "~$beta.xlsx"], Markers());

        document.IsReadOnly = true;
        Assert.Empty(Markers());
        document.IsReadOnly = false;
        Assert.Equal(2, Markers().Count);

        locks.ReleaseAll();
        Assert.Empty(Markers());
    }

    [Fact]
    public void Loading_untitled_and_embedded_documents_take_no_lock()
    {
        Locks();
        _workspace.Open(new OpenDocument(ModuleKind.Documents, "new", new Panel(), new UndoStack()));
        _workspace.Open(new OpenDocument(ModuleKind.Documents, "loading", new Panel(), new UndoStack()) { IsLoading = true, LoadingPath = NewFile("x.odt") });
        var host = Saved(NewFile("host.odt"));
        host.IsReadOnly = true;
        var embedded = Saved(NewFile("inner.odt"));
        embedded.BindToHost(host, "inner of host");
        _workspace.Open(embedded);

        Assert.Empty(Markers());
    }

    [Fact]
    public void A_reopened_document_keeps_the_lock_when_its_old_copy_closes()
    {
        Locks();
        var path = NewFile("report.odt");
        var old = Saved(path);
        _workspace.Open(old);
        var reloaded = Saved(path);
        _workspace.Open(reloaded);
        _workspace.Close(old);
        Assert.Equal(2, Markers().Count);

        _workspace.Close(reloaded);
        Assert.Empty(Markers());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_foreign_marker_opens_read_only_and_is_never_touched(bool office)
    {
        var locks = Locks();
        var path = NewFile("Budget.xlsx");
        var marker = Path.Combine(_folder, office ? "~$Budget.xlsx" : ".~lock.Budget.xlsx#");
        var content = office ? new OwnerFileFormat(new CodePages()).Write("Mario Rossi", OwnerFileLayout.Excel) : Encoding.UTF8.GetBytes(",Mario Rossi,PC-UFFICIO,03.10.2026 14:05,;");
        File.WriteAllBytes(marker, content);

        var document = Saved(path);
        _workspace.Open(document);

        Assert.True(document.IsReadOnly);
        var holder = locks.Obstacle(document, path)!;
        Assert.Equal("Mario Rossi", holder.User);
        locks.Accept(document, path, holder);
        document.IsReadOnly = false;
        Assert.Null(locks.Obstacle(document, path));
        Assert.False(document.IsReadOnly);

        _workspace.Close(document);
        Assert.Equal(content, File.ReadAllBytes(marker));
        Assert.Equal([Path.GetFileName(marker)], Markers());
    }

    [Fact]
    public void Locks_left_by_a_killed_process_of_ours_are_recovered()
    {
        var path = NewFile("Document.docx");
        _running.Add(7);
        Assert.True(Sharing(process: 7).Claim(path));
        Assert.False(Sharing().Holder(path)!.IsMine);

        _running.Remove(7);
        var later = Sharing();
        Assert.True(later.Holder(path)!.IsStale);
        Assert.True(later.Claim(path));
        Assert.False(later.Holder(path)!.IsStale);
        Assert.True(later.Release(path));
        Assert.Empty(Markers());
    }

    [Fact]
    public void An_owner_file_written_after_our_crash_belongs_to_office()
    {
        var path = NewFile("Document.docx");
        Sharing(process: 7).Claim(path);
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "~$cument.docx"), DateTime.UtcNow.AddMinutes(5));

        Assert.False(Sharing().Holder(path)!.IsMine);
    }

    [Fact]
    public void Two_documents_that_share_one_word_marker_are_told_apart()
    {
        var first = NewFile("a1-bb-cc.docx");
        var second = NewFile("a2-bb-cc.docx");
        var sharing = Sharing();
        Assert.True(sharing.Claim(first));
        Assert.Null(sharing.Holder(second));
        Assert.True(sharing.Claim(second));
        Assert.True(sharing.Release(first));
        Assert.True(File.Exists(Path.Combine(_folder, "~$-bb-cc.docx")));

        _running.Add(2);
        Assert.Null(Sharing(process: 2).Holder(first));

        Assert.True(sharing.Release(second));
        Assert.Empty(Markers());

        File.WriteAllBytes(Path.Combine(_folder, "~$-bb-cc.docx"), new OwnerFileFormat(new CodePages()).Write("Mario", OwnerFileLayout.Word));
        Assert.Equal("a2-bb-cc.docx", sharing.Holder(first)!.PossiblyOf);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_opens_read_only_without_failing()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "closed"));
        var path = Path.Combine(folder.FullName, "r.docx");
        File.WriteAllText(path, "x");
        var mode = File.GetUnixFileMode(folder.FullName);
        File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            Assert.False(Sharing().Claim(path));
            Assert.Equal(FileWriteBlock.FolderNotWritable, new FileWriteAccess(new FileFailureClassifier()).Blocker(path));
            Locks();
            var document = Saved(path);
            _workspace.Open(document);
            Assert.True(document.IsReadOnly);
        }
        finally
        {
            File.SetUnixFileMode(folder.FullName, mode);
        }
    }

    [Fact]
    public void A_symbolic_link_and_its_target_share_one_lock()
    {
        if (OperatingSystem.IsWindows()) return;
        var path = NewFile("real.odt");
        var other = Directory.CreateDirectory(Path.Combine(_folder, "links"));
        var link = Path.Combine(other.FullName, "link.odt");
        File.CreateSymbolicLink(link, path);

        Assert.True(Sharing().Claim(link));

        Assert.Contains(".~lock.real.odt#", Markers());
        _running.Add(2);
        Assert.False(Sharing(process: 2).Holder(path)!.IsMine);
    }

    [Theory]
    [InlineData("Document.docx", "~$cument.docx")]
    [InlineData("01-12-20.docx", "~$-12-20.docx")]
    [InlineData("Letters.odt", "~$etters.odt")]
    [InlineData("owner.docx", "~$owner.docx")]
    [InlineData("Quarterly.xlsx", "~$Quarterly.xlsx")]
    [InlineData("Quarterly.pptx", "~$Quarterly.pptx")]
    [InlineData("notes.txt", null)]
    [InlineData("~$cument.docx", null)]
    public void Owner_files_are_named_as_office_names_them(string name, string? expected) =>
        Assert.Equal(expected, Path.GetFileName(new OfficeOwnerNames().PathOf(Path.Combine(_folder, name))));

    [Theory]
    [InlineData(OwnerFileLayout.Word, 162, 54, 0)]
    [InlineData(OwnerFileLayout.Excel, 165, 55, 0x20)]
    [InlineData(OwnerFileLayout.PowerPoint, 165, 55, 0)]
    public void Owner_files_have_the_office_layout_and_read_back(OwnerFileLayout layout, int length, int wideAt, byte afterName)
    {
        var format = new OwnerFileFormat(new CodePages());
        var content = format.Write("Zoë", layout);

        Assert.Equal(length, content.Length);
        Assert.Equal(3, content[0]);
        Assert.Equal((byte)'Z', content[1]);
        Assert.Equal(afterName, content[4]);
        Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(content.AsSpan(wideAt)));
        Assert.Equal("Zoë", Encoding.Unicode.GetString(content, wideAt + 2, 6));
        Assert.All(Enum.GetValues<OwnerFileLayout>(), assumed => Assert.Equal("Zoë", format.Read(content, assumed)));
        Assert.Equal(52, format.Read(format.Write(new string('m', 80), layout), layout)!.Length);
        Assert.Null(format.Read([], layout));
    }
}
