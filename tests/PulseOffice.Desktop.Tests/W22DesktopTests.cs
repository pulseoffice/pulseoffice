using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Units;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class W22DesktopTests : IDisposable
{
    private readonly UiThreadSession Session;

    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-w22-" + Guid.NewGuid().ToString("N"));

    public W22DesktopTests(HeadlessDesktopSession headless)
    {
        Session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Suite(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public ShellWindow Window => window;

        public IDocumentWorkspace Workspace => Service<IDocumentWorkspace>();

        public async Task<CommandOutcome> Run(string id)
        {
            var outcome = await Service<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(id))!, Workspace.Context);
            Dispatcher.UIThread.RunJobs();
            return outcome;
        }

        public bool Enabled(string id) => registry.Find(new CommandId(id))!.IsEnabled(Workspace.Context);

        public void Type(string text)
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, physical, null);
            window.KeyRelease(key, modifiers, physical, null);
            Dispatcher.UIThread.RunJobs();
        }

        public ValueTask DisposeAsync()
        {
            window.Close();
            return provider.DisposeAsync();
        }
    }

    private static async Task<Suite> Open(string module)
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var suite = new Suite(provider, registry, window);
        await suite.Run($"shell.file.new.{module}");
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)suite.Workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        return suite;
    }

    [Fact]
    public Task AutoSum_writes_a_formula_and_leaves_the_menu_bar_closed() => Session.Dispatch(async () =>
    {
        await using var ledger = await Open("sheets");
        ledger.Type("4");
        ledger.Press(Key.Enter, PhysicalKey.Enter);
        ledger.Window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
        ledger.Window.KeyPress(Key.OemPlus, RawInputModifiers.Alt, PhysicalKey.Equal, "=");
        ledger.Window.KeyRelease(Key.OemPlus, RawInputModifiers.Alt, PhysicalKey.Equal, "=");
        ledger.Window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(ledger.Window.GetVisualDescendants().OfType<PulseOffice.Shell.Surfaces.CommandMenuBar>().Single().IsOpen);
        Assert.IsType<Avalonia.Controls.TextBox>(ledger.Window.FocusManager?.GetFocusedElement());
        ledger.Press(Key.Enter, PhysicalKey.Enter);

        var sheet = ledger.Service<PulseOffice.Sheets.UI.IActiveSheetContext>();
        Assert.Equal("=SUM(A1)", sheet.Workbook!.Sheets[0][new PulseOffice.Sheets.Addressing.CellAddress(1, 0)].Formula);
        Assert.False(ledger.Window.GetVisualDescendants().OfType<PulseOffice.Shell.Surfaces.CommandMenuBar>().Single().IsOpen);
    }, CancellationToken.None);

    [Fact]
    public Task Round346_AutoSum_on_empty_cells_keeps_the_keyboard_in_the_editor_every_time() => Session.Dispatch(async () =>
    {
        await using var ledger = await Open("sheets");
        var menu = ledger.Window.GetVisualDescendants().OfType<PulseOffice.Shell.Surfaces.CommandMenuBar>().Single();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            ledger.Window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
            ledger.Window.KeyPress(Key.OemPlus, RawInputModifiers.Alt, PhysicalKey.Equal, "=");
            ledger.Window.KeyRelease(Key.OemPlus, RawInputModifiers.Alt, PhysicalKey.Equal, "=");
            ledger.Window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
            Dispatcher.UIThread.RunJobs();

            Assert.False(menu.IsOpen);
            Assert.IsType<Avalonia.Controls.TextBox>(ledger.Window.FocusManager?.GetFocusedElement());
            ledger.Press(Key.Escape, PhysicalKey.Escape);
            Dispatcher.UIThread.RunJobs();
        }

        var sheet = ledger.Service<PulseOffice.Sheets.UI.IActiveSheetContext>();
        Assert.Null(sheet.Workbook!.Sheets[0][new PulseOffice.Sheets.Addressing.CellAddress(0, 0)].Formula);
    }, CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Round350_AutoSum_from_the_shifted_zero_of_a_Spanish_or_Italian_layout_keeps_the_keyboard_in_the_editor(bool altReleasedFirst) => Session.Dispatch(async () =>
    {
        await using var ledger = await Open("sheets");
        var menu = ledger.Window.GetVisualDescendants().OfType<PulseOffice.Shell.Surfaces.CommandMenuBar>().Single();
        ledger.Window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
        ledger.Window.KeyPress(Key.LeftShift, RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null);
        ledger.Window.KeyPress(Key.D0, RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.Digit0, "=");
        ledger.Window.KeyRelease(Key.D0, RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.Digit0, "=");
        if (altReleasedFirst)
        {
            ledger.Window.KeyRelease(Key.LeftAlt, RawInputModifiers.Shift, PhysicalKey.AltLeft, null);
            ledger.Window.KeyRelease(Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null);
        }
        else
        {
            ledger.Window.KeyRelease(Key.LeftShift, RawInputModifiers.Alt, PhysicalKey.ShiftLeft, null);
            ledger.Window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
        }
        Dispatcher.UIThread.RunJobs();

        Assert.False(menu.IsOpen);
        var editor = Assert.IsType<Avalonia.Controls.TextBox>(ledger.Window.FocusManager?.GetFocusedElement(), exactMatch: false);
        ledger.Type("5");
        Assert.Contains("5", editor.Text, StringComparison.Ordinal);
        ledger.Press(Key.Escape, PhysicalKey.Escape);
        Dispatcher.UIThread.RunJobs();

        var sheet = ledger.Service<PulseOffice.Sheets.UI.IActiveSheetContext>();
        Assert.Null(sheet.Workbook!.Sheets[0][new PulseOffice.Sheets.Addressing.CellAddress(0, 0)].Formula);
    }, CancellationToken.None);

    [Fact]
    public Task Round350_Ctrl_Home_with_frozen_panes_goes_to_the_first_scrolling_cell() => Session.Dispatch(async () =>
    {
        await using var ledger = await Open("sheets");
        var sheet = ledger.Service<PulseOffice.Sheets.UI.IActiveSheetContext>();
        sheet.Workbook!.Sheets[0].Frozen = new PulseOffice.Sheets.FrozenPanes(1, 1);
        ledger.Press(Key.Home, PhysicalKey.Home, RawInputModifiers.Control);

        Assert.Equal(new PulseOffice.Sheets.Addressing.CellAddress(1, 1), sheet.Selection.Start);
    }, CancellationToken.None);

    [Fact]
    public Task Round346_Shift_F2_opens_the_note_of_the_cell_for_typing() => Session.Dispatch(async () =>
    {
        await using var ledger = await Open("sheets");
        ledger.Press(Key.F2, PhysicalKey.F2, RawInputModifiers.Shift);
        ledger.Type("Check");

        var editor = Assert.IsType<Avalonia.Controls.TextBox>(ledger.Window.FocusManager?.GetFocusedElement(), exactMatch: false);
        Assert.Contains("Check", editor.Text, StringComparison.Ordinal);
    }, CancellationToken.None);

    [Fact]
    public Task The_picture_of_a_dragged_object_follows_the_pointer_in_the_window() => Session.Dispatch(async () =>
    {
        await using var folio = await Open("documents");
        var overlay = folio.Service<IDragPictureOverlay>();
        folio.Service<IExchangeDragDrop>().AcceptDrops(folio.Window);
        var shape = new PulseOffice.Drawing.Shapes.ShapeObject { Id = "s", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle };
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));

        overlay.Begin(new PulseOffice.Exchange.ExchangePackage
        {
            Id = "p",
            Origin = PulseOffice.Foundation.Modules.ModuleKind.Documents,
            Content = new PulseOffice.Exchange.ObjectsContent([new PulseOffice.Exchange.ExchangedObject(shape, size)]),
            Representations = [],
        });
        folio.Window.DragDrop(new Point(300, 200), Avalonia.Input.Raw.RawDragEventType.DragEnter, new Avalonia.Input.DataTransfer(), Avalonia.Input.DragDropEffects.Copy);
        folio.Window.DragDrop(new Point(340, 220), Avalonia.Input.Raw.RawDragEventType.DragOver, new Avalonia.Input.DataTransfer(), Avalonia.Input.DragDropEffects.Copy);

        var picture = Assert.Single(folio.Window.DragLayer.Children);
        Assert.IsType<Avalonia.Controls.Image>(picture);
        Assert.True(picture.IsVisible);
        overlay.End();
        Assert.Empty(folio.Window.DragLayer.Children);
    }, CancellationToken.None);

    [Fact]
    public Task A_bitmap_of_a_shape_keeps_the_text_that_overflows_it() => Session.Dispatch(async () =>
    {
        await using var deck = await Open("presentations");
        var target = deck.Service<PulseOffice.Presentations.UI.IActiveDeckContext>().Target!;
        var place = new DocumentRect(Twip.FromCentimeters(4), Twip.FromCentimeters(8), Twip.FromCentimeters(4), Twip.FromCentimeters(1));
        var shape = new PulseOffice.Drawing.Shapes.ShapeObject { Id = "s", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle, Text = "one two three four five six seven eight nine ten eleven twelve" };
        var element = new PulseOffice.Presentations.ObjectElement { Id = target.Deck.NextId(), Bounds = place, ZOrder = 9, Content = shape };
        var slide = target.CurrentSlide()!;
        target.Actions.InsertObject(slide, element);
        target.Select([slide.Find(element.Id)!]);

        Assert.Equal(CommandOutcomeKind.Ran, (await deck.Run("deck.convert.bitmap")).Kind);

        var picture = slide.Elements.OfType<PulseOffice.Presentations.ObjectElement>().Single(item => item.Content is PulseOffice.Drawing.Assets.RasterImageObject);
        Assert.True(picture.Bounds.Height.Value > 1.5 * place.Height.Value, $"{picture.Bounds}");
    }, CancellationToken.None);
}
