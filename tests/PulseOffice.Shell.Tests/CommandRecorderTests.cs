using Xunit;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;

namespace PulseOffice.Shell.Tests;

public sealed class CommandRecorderTests
{
    private static CommandDefinition Command(string id) => new() { Id = new CommandId(id), Execute = (_, _) => Task.CompletedTask };

    [Theory]
    [InlineData("ledger.data.refresh")]
    [InlineData("ledger.database.refresh")]
    [InlineData("ledger.data.providerRefresh")]
    [InlineData("ledger.data.provider")]
    [InlineData("ledger.data.xmlSource")]
    [InlineData("folio.tools.updateLinks")]
    [InlineData("folio.tools.updateAll")]
    [InlineData("folio.links.update")]
    [InlineData("folio.mailMerge.run")]
    [InlineData("folio.hyperlink.open")]
    [InlineData("ledger.image.externalEdit")]
    public void Una_macro_non_raggiunge_dati_esterni_rete_o_processi_attraverso_i_comandi(string command) =>
        Assert.False(new ScriptableCommandPolicy().Allows(new CommandId(command)));

    [Theory]
    [InlineData("ledger.trace.refresh")]
    [InlineData("ledger.data.pivotRefresh")]
    [InlineData("deck.slide.add")]
    public void I_comandi_interni_al_documento_restano_permessi(string command) =>
        Assert.True(new ScriptableCommandPolicy().Allows(new CommandId(command)));

    [Fact]
    public void Commands_outside_the_undo_history_are_neither_recorded_nor_run_by_a_macro()
    {
        var protect = Command("ledger.review.protectSheet") with { OutsideHistory = true };
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), new DocumentWorkspace());
        recorder.Start();
        recorder.Note(protect);

        Assert.Empty(recorder.Stop().Commands);
        Assert.False(new ScriptableCommandPolicy().Allows(protect));
    }

    [Fact]
    public void RegistraSoloMentreEAcceso()
    {
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), new DocumentWorkspace());
        recorder.Note(Command("ledger.format.bold"));
        recorder.Start();
        recorder.Note(Command("ledger.format.italic"));
        recorder.Note(Command("deck.slide.add"));

        Assert.Equal(new[] { "ledger.format.italic", "deck.slide.add" }, recorder.Stop().Commands.Select(id => id.Value).ToArray());
        Assert.False(recorder.IsRecording);
    }

    private static OpenDocument Document(string title) =>
        new(PulseOffice.Foundation.Modules.ModuleKind.Sheets, title, new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());

    [Fact]
    public void Recording_belongs_to_the_document_where_it_started_and_ignores_the_other_tabs()
    {
        var workspace = new DocumentWorkspace();
        var first = Document("primo");
        var second = Document("secondo");
        workspace.Open(first);
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), workspace);

        recorder.Start();
        recorder.Note(Command("ledger.format.bold"));
        workspace.Open(second);
        recorder.Note(Command("ledger.format.italic"));
        workspace.Activate(first);
        recorder.Note(Command("ledger.format.underline"));
        var recorded = recorder.Stop();

        Assert.Same(first, recorded.Owner);
        Assert.Equal(new[] { "ledger.format.bold", "ledger.format.underline" }, recorded.Commands.Select(id => id.Value).ToArray());
    }

    [Fact]
    public void LaMacroRichiamaIComandiInOrdine()
    {
        var script = new JavaScriptMacroWriter().Write([new CommandStep(new CommandId("deck.slide.add")), new CommandStep(new CommandId("x\"y"))]);

        Assert.Equal("app.Run(\"deck.slide.add\");\napp.Run(\"x\\\"y\");\n", script);
    }

    [Fact]
    public void NonRegistraIlProprioInterruttoreNeIComandiCheAppRunRifiuta()
    {
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), new DocumentWorkspace());
        recorder.Start();
        recorder.Note(Command("shell.tools.recordMacro"));
        recorder.Note(Command("shell.file.save"));
        recorder.Note(Command("ledger.format.bold"));

        Assert.Equal(new[] { "ledger.format.bold" }, recorder.Stop().Commands.Select(id => id.Value).ToArray());
    }

    [Fact]
    public void Direct_edits_are_recorded_as_script_calls_and_consecutive_typing_is_joined()
    {
        var workspace = new DocumentWorkspace();
        var model = new object();
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "testo", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = model };
        workspace.Open(document);
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), workspace);

        recorder.Start();
        recorder.NoteCall(model, new ScriptCallStep("sheet", "Write", ["A1", 4.5]));
        recorder.NoteCall(new object(), new ScriptCallStep("sheet", "Write", ["B1", "x"]));
        recorder.NoteCall(model, new ScriptCallStep("doc", "InsertText", ["Ci"], AppendsText: true));
        recorder.NoteCall(model, new ScriptCallStep("doc", "InsertText", ["ao\""], AppendsText: true));
        var recorded = recorder.Stop();

        Assert.Equal("sheet.Write(\"A1\", 4.5);\ndoc.InsertText(\"Ciao\\\"\");\n", new JavaScriptMacroWriter().Write(recorded.Steps));
    }

    [Fact]
    public void Typing_somewhere_else_records_the_caret_first_and_starts_a_new_insertion()
    {
        var workspace = new DocumentWorkspace();
        var model = new object();
        workspace.Open(new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "testo", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = model });
        var place = new MovingPlace { Cell = "1" };
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), workspace, [place]);

        recorder.Start();
        recorder.NoteCall(model, new ScriptCallStep("doc", "InsertText", ["a"], AppendsText: true), recorder.Locate());
        recorder.NoteCall(model, new ScriptCallStep("doc", "InsertText", ["b"], AppendsText: true), recorder.Locate());
        place.Cell = "2";
        recorder.NoteCall(model, new ScriptCallStep("doc", "InsertText", ["c"], AppendsText: true), recorder.Locate());

        Assert.Equal("sheet.Select(\"1\");\ndoc.InsertText(\"ab\");\nsheet.Select(\"2\");\ndoc.InsertText(\"c\");\n",
            new JavaScriptMacroWriter().Write(recorder.Stop().Steps));
    }

    private sealed class MovingPlace : IRecordedPlace
    {
        public string Cell { get; set; } = "A1";

        public IReadOnlyList<ScriptCallStep> Of(object model) => [new ScriptCallStep("sheet", "Select", [Cell])];
    }

    [Fact]
    public void A_recorded_command_selects_the_cells_it_was_run_on()
    {
        var workspace = new DocumentWorkspace();
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Sheets, "one", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = new object() };
        workspace.Open(document);
        var place = new MovingPlace();
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), workspace, [place]);
        recorder.Start();

        void Run(string cell, string command)
        {
            place.Cell = cell;
            recorder.Note(Command(command), recorder.Locate());
        }

        Run("B2", "ledger.format.bold");
        Run("B2", "ledger.format.italic");
        Run("C3:D4", "ledger.format.underline");

        Assert.Equal(
            "sheet.Select(\"B2\");\napp.Run(\"ledger.format.bold\");\napp.Run(\"ledger.format.italic\");\nsheet.Select(\"C3:D4\");\napp.Run(\"ledger.format.underline\");\n",
            new JavaScriptMacroWriter().Write(recorder.Stop().Steps));
    }
}
