using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Forms;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Scripting;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Forms;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFormRunModeTests
{
    private static (FolioScene Scene, FolioFormEvents Events, FormDesignMode Design) Prepare()
    {
        var scene = new FolioScene();
        var size = new DocumentSize(Twip.FromCentimeters(3), Twip.FromCentimeters(1));
        var box = new FormControlObject { Id = "check", ControlKind = FormControlKind.CheckBox };
        scene.Editor.Insert((documents, at) => documents.InsertObject(scene.Document, scene.History,
            new AnchoredObject("c1", new AsCharacterAnchor(at.ParagraphId), new EmbeddedContent(box), size), at), "test");
        var design = new FormDesignMode();
        var events = new FolioFormEvents(design, new FormControlInteraction(), scene.Services.GetRequiredService<IFolioObjectEditing>(),
            null!, [], null!, null!, null!, null!, null!, NullLogger<FolioFormEvents>.Instance,
            scene.Services.GetRequiredService<PulseOffice.UI.Controls.Forms.IFormControlFieldEditor>(), new FormFocusOrder(new FormControlCatalog()));
        return (scene, events, design);
    }

    private static CheckState State(FolioScene scene) =>
        ((FormControlObject)((EmbeddedContent)scene.Document.Objects.Find("c1")!.Content).Value).Properties.Value.Checked;

    [Fact]
    public Task A_click_in_run_mode_toggles_a_check_box_and_undoes() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, events, _) = Prepare();

        Assert.True(events.Activate(scene.Editor, new FolioControlPress("c1", 0.5, 0.5, 80, 20)));

        Assert.Equal(CheckState.Checked, State(scene));
        Assert.Null(scene.Editor.SelectedObjectId);
        scene.History.Undo();
        Assert.Equal(CheckState.Unchecked, State(scene));
    }, CancellationToken.None);

    [Fact]
    public Task In_design_mode_a_click_is_left_to_selection() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, events, design) = Prepare();
        design.Set(true);

        Assert.False(events.Activate(scene.Editor, new FolioControlPress("c1", 0.5, 0.5, 80, 20)));
        Assert.Equal(CheckState.Unchecked, State(scene));
    }, CancellationToken.None);

    [Fact]
    public Task Automatic_focus_selects_the_first_control_and_typing_never_replaces_it() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, events, design) = Prepare();
        events.FocusFirst(scene.Editor, _ => null);
        Assert.Null(scene.Editor.SelectedObjectId);

        scene.Document.FormSettings = scene.Document.FormSettings with { AutomaticFocus = true };
        events.FocusFirst(scene.Editor, _ => null);
        Assert.Equal("c1", scene.Editor.SelectedObjectId);
        Assert.True(events.HoldsKeyboard(scene.Editor));

        scene.Type("x");
        Assert.NotNull(scene.Document.Objects.Find("c1"));
        scene.Type(" ");
        Assert.Equal(CheckState.Checked, State(scene));

        design.Set(true);
        Assert.False(events.HoldsKeyboard(scene.Editor));
    }, CancellationToken.None);
}
