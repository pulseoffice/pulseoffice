using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FormatPanelFrameworkTests
{
    private sealed class Target(params string[] capabilities) : IFramedFormatTarget, IMediaFormatTarget, ILabelledFormatTarget, IPlacedFormatTarget
    {
        public string Identity => "t";

        public object State => Identity;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) { }

        public ObjectFrame Frame => new(0, 0, 1, 1, false, null);

        public ObjectFrameLimits Limits => new("x", "y", 0, 10, 10);

        public void ChangeFrame(string field, ObjectFrame frame) { }

        public MediaPlaybackOptions Media => new(false, false, false, 1, default, default, default, default);

        public void ChangeMedia(string field, MediaPlaybackOptions options) { }

        public bool HasName => false;

        public ObjectLabels Labels => new(null, null, null);

        public void ChangeLabels(string field, ObjectLabels labels) { }

        public IReadOnlyList<FormatChoice> Placement => capabilities.Contains("placement") ? [new FormatChoice("k", "l", ["a"], 0)] : [];

        public void ChoosePlacement(string key, int index) { }
    }

    [Fact]
    public void Consecutive_changes_to_one_field_are_one_undo_step()
    {
        var history = new UndoStack();
        var rounds = new FormatEditRounds();
        var value = 0;
        void Set(string field, int next)
        {
            var before = value;
            using (history.BeginTransaction("format", rounds.Key("object", field)))
            {
                value = next;
                history.Push(new DelegateAction("format", () => value = next, () => value = before));
            }
        }

        Set("width", 1);
        Set("width", 2);
        Set("width", 3);
        Set("height", 4);
        rounds.Close();
        Set("height", 5);

        Assert.Equal(3, history.DoneDescriptions.Count);
        history.Undo();
        Assert.Equal(4, value);
        history.Undo();
        Assert.Equal(3, value);
        history.Undo();
        Assert.Equal(0, value);
    }

    [Fact]
    public void Rounds_of_different_objects_never_merge()
    {
        var rounds = new FormatEditRounds();
        var first = rounds.Key("a", "fill");
        var second = rounds.Key("b", "fill");

        Assert.False(second.Continues(first));
        Assert.True(rounds.Key("b", "fill").Continues(second));
    }

    [Fact]
    public void Object_sections_follow_the_target_capabilities()
    {
        var sections = new ObjectFormatSections(new TextCatalog(UiLanguage.English));

        Assert.Equal(["size", "media", "properties"], sections.Sections(new Target()).Select(section => section.Key));
        Assert.Equal(["size", "placement", "media", "properties"], sections.Sections(new Target("placement")).Select(section => section.Key));
    }
}
