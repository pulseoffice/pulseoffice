using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckShowMacrosTests
{
    [Theory]
    [InlineData("Greet")]
    [InlineData("Standard.Module1.Greet")]
    public async Task Run_a_macro_interaction_runs_the_named_deck_macro_through_the_guarded_runner(string reference)
    {
        var deck = new Presentation();
        deck.Macros.Store(new DocumentMacro("Greet", MacroLanguage.JavaScript, "1"));
        var runner = new Recording();

        await new DeckShowMacros(new FakeGlobals(), runner, new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), new NotificationHistory(TimeProvider.System)), new TextCatalog(UiLanguage.Italian)).RunAsync(deck, reference, TestContext.Current.CancellationToken);

        var call = Assert.Single(runner.Calls);
        Assert.Equal("Greet", call.Name);
        Assert.Same(deck, call.Holder);
        Assert.Equal(ModuleKind.Presentations, call.Module);
        Assert.Equal("Interaction", call.Globals["event"]);
    }

    private sealed class FakeGlobals : IModuleScriptGlobals
    {
        public ModuleKind Module => ModuleKind.Presentations;

        public IReadOnlyDictionary<string, object> Globals { get; } = new Dictionary<string, object> { ["deck"] = new object() };
    }

    private sealed class Recording : IDocumentMacroRunner
    {
        public List<DocumentMacroCall> Calls { get; } = [];

        public Task<ScriptResult?> RunAsync(DocumentMacroCall call, CancellationToken ct = default)
        {
            Calls.Add(call);
            return Task.FromResult<ScriptResult?>(null);
        }
    }
}
