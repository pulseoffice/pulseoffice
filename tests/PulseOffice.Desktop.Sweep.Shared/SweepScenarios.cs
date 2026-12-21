using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

internal sealed record SweepStage(ServiceProvider Provider, ShellWindow Window, IDocumentWorkspace Workspace)
{
    public T Service<T>() where T : notnull => Provider.GetRequiredService<T>();

    public void Type(string text)
    {
        Window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
    }
}

internal interface ISweepScenario
{
    string Name { get; }

    IReadOnlySet<string> Modules { get; }


    Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry);

    bool Covers(CommandDefinition command, bool enabledInTypicalContext) =>
        command.Module != ModuleKind.Shell && !enabledInTypicalContext;
}

internal interface IRefusalScenario : ISweepScenario
{
    bool ISweepScenario.Covers(CommandDefinition command, bool enabledInTypicalContext) => command.Module != ModuleKind.Shell;
}

internal sealed class TypicalScenario : ISweepScenario
{
    public string Name => "typical";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets", "documents", "presentations" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry) => Task.CompletedTask;

    public bool Covers(CommandDefinition command, bool enabledInTypicalContext) => true;
}

internal sealed class ReadOnlyScenario : IRefusalScenario
{
    public string Name => "readOnly";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets", "documents", "presentations" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        stage.Workspace.Active!.IsReadOnly = true;
        Dispatcher.UIThread.RunJobs();
        return Task.CompletedTask;
    }
}

internal sealed class ProtectedSheetScenario : IRefusalScenario
{
    public string Name => "protectedSheet";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        var sheet = stage.Service<PulseOffice.Sheets.UI.IActiveSheetContext>();
        var worksheet = sheet.Workbook!.Sheets[sheet.SheetIndex];
        worksheet.Protection = worksheet.Protection with { IsEnabled = true };
        sheet.RequestRefresh();
        Dispatcher.UIThread.RunJobs();
        return Task.CompletedTask;
    }
}

internal sealed class CellEditScenario : ISweepScenario
{
    public string Name => "cellEdit";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        stage.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        stage.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        stage.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        stage.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        stage.Type("in modifica");
        return Task.CompletedTask;
    }
}

internal sealed class SelectedObjectScenario(bool typing) : ISweepScenario
{
    public string Name => typing ? "shapeText" : "object";

    public IReadOnlySet<string> Modules { get; } = typing
        ? new HashSet<string> { "sheets", "presentations" }
        : new HashSet<string> { "sheets", "documents", "presentations" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        var size = new PulseOffice.Foundation.Units.DocumentSize(PulseOffice.Foundation.Units.Twip.FromCentimeters(5), PulseOffice.Foundation.Units.Twip.FromCentimeters(3));
        switch (stage.Workspace.Active!.Module)
        {
            case ModuleKind.Sheets:
                stage.Service<PulseOffice.Sheets.UI.ISheetImageInsertion>().InsertObject(
                    new PulseOffice.Drawing.Shapes.ShapeObject { Id = Guid.NewGuid().ToString("N"), Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle }, size, "sweep");
                break;
            case ModuleKind.Documents:
                var editor = stage.Service<PulseOffice.Documents.UI.IActiveFolioContext>().Target!.Editor;
                stage.Service<PulseOffice.Documents.UI.Editing.IFolioObjectEditing>().InsertTextFrame(editor, size);
                break;
            default:
                var target = stage.Service<PulseOffice.Presentations.UI.IActiveDeckContext>().Target!;
                var slide = target.CurrentSlide()!;
                var element = new PulseOffice.Presentations.ObjectElement
                {
                    Id = target.Deck.NextId(),
                    Bounds = new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.FromCentimeters(3), PulseOffice.Foundation.Units.Twip.FromCentimeters(3), size.Width, size.Height),
                    ZOrder = slide.Elements.Count,
                    Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = target.Deck.NextId(), Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle },
                };
                target.Actions.InsertElement(slide, element);
                target.Select([element]);
                break;
        }
        Dispatcher.UIThread.RunJobs();
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)stage.Workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        if (!typing) return Task.CompletedTask;
        stage.Type("Forma");
        var editing = stage.Workspace.Active!.Module == ModuleKind.Sheets
            ? stage.Service<PulseOffice.Sheets.UI.IActiveSheetContext>().ShapeText?.IsActive == true
            : stage.Service<PulseOffice.Presentations.UI.IActiveDeckContext>().Target!.IsTyping();
        Assert.True(editing, "typing on the selected shape did not open its text");
        return Task.CompletedTask;
    }
}

internal sealed class ProtectedSectionScenario : IRefusalScenario
{
    public string Name => "protectedSection";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "documents" };


    public Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        var editor = stage.Service<PulseOffice.Documents.UI.IActiveFolioContext>().Target!.Editor;
        var sections = stage.Service<PulseOffice.Documents.Editing.ISectionEditing>();
        editor.Change(() => sections.Wrap(editor.Document, editor.History, editor.ParagraphRange(),
            new PulseOffice.Documents.Editing.SectionSettings("Riservata", PulseOffice.Documents.Blocks.SectionColumns.Single, true, false)));
        Dispatcher.UIThread.RunJobs();
        return Task.CompletedTask;
    }
}

internal sealed class PresentingScenario : ISweepScenario
{
    public string Name => "presenting";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "presentations" };


    public async Task ArrangeAsync(SweepStage stage, CommandExecutor executor, CommandRegistry registry)
    {
        await executor.ExecuteAsync(registry.Find(new CommandId("deck.present"))!, stage.Workspace.Context);
        Dispatcher.UIThread.RunJobs();
        stage.Window.Activate();
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)stage.Workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
    }
}
internal static class SweepScenarios
{
    public static IReadOnlyList<ISweepScenario> All { get; } =
    [
        new TypicalScenario(),
        new SelectedObjectScenario(typing: false),
        new SelectedObjectScenario(typing: true),
        new CellEditScenario(),
        new ReadOnlyScenario(),
        new ProtectedSheetScenario(),
        new ProtectedSectionScenario(),
        new PresentingScenario(),
    ];
}
