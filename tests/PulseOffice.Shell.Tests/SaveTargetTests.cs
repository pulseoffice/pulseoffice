using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class SaveTargetTests : IDisposable
{
    private static readonly FileFilter Native = new("ODT", [".odt", ".fodt"]);
    private static readonly FileFilter Word = new("DOCX", ["*.docx"]);
    private static readonly FileFilter Plain = new("TXT", ["txt"]);

    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-target-").FullName;
    private readonly DocumentWorkspace _workspace = new();
    private readonly Chooser _chooser = new();
    private readonly Prompt _prompt = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Chooser : IFileDialogService
    {
        public Queue<ChosenFile?> Answers { get; } = [];

        public List<string> Suggested { get; } = [];

        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) => Task.FromResult<ChosenFile?>(null);

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
        {
            Suggested.Add(suggestedName);
            return Task.FromResult(Answers.Dequeue());
        }
    }

    private sealed class Prompt : ISaveTargetPrompt
    {
        public List<string> Asked { get; } = [];

        public bool? KeepsExtension { get; set; }

        public SaveTargetAnswer Answer { get; set; } = SaveTargetAnswer.Cancel;

        public Task<bool?> KeepsExtensionAsync(string path, FileFilter selected, CancellationToken ct = default)
        {
            Asked.Add("format");
            return Task.FromResult(KeepsExtension);
        }

        public Task<SaveTargetAnswer> ConfirmReplacementAsync(string path, CancellationToken ct = default)
        {
            Asked.Add("replace " + Path.GetFileName(path));
            return Task.FromResult(Answer);
        }

        public Task<SaveTargetAnswer> RefuseOpenDocumentAsync(string path, string document, CancellationToken ct = default)
        {
            Asked.Add("open " + document);
            return Task.FromResult(Answer);
        }
    }

    private static ChosenFile Chosen(string path, FileFilter? filter = null, bool pending = false) => new(path, Path.GetFileName(path))
    {
        OpenRead = _ => throw new InvalidOperationException(),
        OpenWrite = _ => throw new InvalidOperationException(),
        Filter = filter,
        ExtensionPending = pending,
    };

    private SaveTargetDialogService Service(HostSystemKind host = HostSystemKind.Linux) =>
        new(_chooser, new SaveTargetResolver(new SaveNameCorrection()), _prompt, new OpenFileHolders(_workspace, new FixedHostSystem(host)));

    private string Existing(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, "old");
        return path;
    }

    private void Open(string path)
    {
        var document = new OpenDocument(ModuleKind.Documents, Path.GetFileName(path), new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        document.RestoreLocation(path);
        _workspace.Open(document);
    }

    private Task<ChosenFile?> Save(string? own = null, bool nameOnly = false, HostSystemKind host = HostSystemKind.Linux) =>
        Service(host).SaveFileAsync(new SaveFileRequest("Save", "letter.odt", [Native, Word, Plain]) { OwnPath = own, NameOnly = nameOnly }, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("due", "DOCX", true, "due.docx")]
    [InlineData("due", null, true, "due.odt")]
    [InlineData("letter.odt", "DOCX", false, "letter.docx")]
    [InlineData("letter.docx", "ODT", false, "letter.docx")]
    [InlineData("letter.fodt", "ODT", false, "letter.fodt")]
    [InlineData("letter.odt", null, false, "letter.odt")]
    [InlineData("report.v2", "DOCX", false, "report.v2.docx")]
    [InlineData("letter.odt.docx", "DOCX", false, "letter.docx")]
    public async Task The_chosen_format_decides_the_extension(string name, string? filter, bool pending, string expected)
    {
        var selected = new[] { Native, Word, Plain }.FirstOrDefault(candidate => candidate.Name == filter);
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, name), selected, pending));

        var saved = await Save();

        Assert.Equal(Path.Combine(_folder, expected), saved?.Path);
        Assert.Empty(_prompt.Asked);
    }

    [Theory]
    [InlineData(true, "letter.txt")]
    [InlineData(false, "letter.docx")]
    [InlineData(null, null)]
    public async Task A_typed_extension_against_a_changed_filter_is_asked(bool? keeps, string? expected)
    {
        _prompt.KeepsExtension = keeps;
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "letter.txt"), Word));

        Assert.Equal(expected, (await Save())?.Name);
        Assert.Equal(["format"], _prompt.Asked);
    }

    [Fact]
    public async Task A_file_the_chooser_did_not_ask_about_is_replaced_only_after_a_yes()
    {
        var path = Existing("due.docx");
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "due"), Word, pending: true));
        Assert.Null(await Save());

        _prompt.Answer = SaveTargetAnswer.Proceed;
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "due"), Word, pending: true));
        Assert.Equal(path, (await Save())?.Path);
        Assert.Equal(["replace due.docx", "replace due.docx"], _prompt.Asked);
    }

    [Fact]
    public async Task A_replacement_the_chooser_confirmed_is_not_asked_again()
    {
        var path = Existing("due.docx");
        _chooser.Answers.Enqueue(Chosen(path, Word));

        Assert.Equal(path, (await Save())?.Path);
        Assert.Empty(_prompt.Asked);
    }

    [Fact]
    public async Task Choosing_another_name_opens_the_chooser_again()
    {
        Existing("due.docx");
        _prompt.Answer = SaveTargetAnswer.ChooseAnother;
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "due"), Word, pending: true));
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "tre"), Word, pending: true));

        Assert.Equal("tre.docx", (await Save())?.Name);
        Assert.Equal(["letter.odt", "due.odt"], _chooser.Suggested);
    }

    [Fact]
    public async Task The_file_of_another_open_document_is_refused_even_through_a_link()
    {
        var path = Existing("open.odt");
        var link = Path.Combine(_folder, "link.odt");
        if (!OperatingSystem.IsWindows()) File.CreateSymbolicLink(link, path);
        else link = path;
        Open(path);
        _chooser.Answers.Enqueue(Chosen(link, Native));

        Assert.Null(await Save());
        Assert.Equal(["open open.odt"], _prompt.Asked);
    }

    [Fact]
    public async Task A_document_may_be_saved_over_its_own_file()
    {
        var path = Existing("open.odt");
        Open(path);
        _chooser.Answers.Enqueue(Chosen(path, Native));

        Assert.Equal(path, (await Save(own: path))?.Path);
        Assert.Empty(_prompt.Asked);
    }

    [Theory]
    [InlineData(HostSystemKind.Windows, true)]
    [InlineData(HostSystemKind.MacOS, true)]
    [InlineData(HostSystemKind.Linux, false)]
    public async Task Path_case_follows_the_system(HostSystemKind host, bool refused)
    {
        Open(Path.Combine(_folder, "Open.odt"));
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "open.odt"), Native));

        Assert.Equal(refused, await Save(host: host) is null);
    }

    [Fact]
    public async Task A_name_used_only_as_a_stem_is_not_asked_about()
    {
        Existing("due.docx");
        _chooser.Answers.Enqueue(Chosen(Path.Combine(_folder, "due"), Word, pending: true));

        Assert.Equal("due.docx", (await Save(nameOnly: true))?.Name);
        Assert.Empty(_prompt.Asked);
    }
}
