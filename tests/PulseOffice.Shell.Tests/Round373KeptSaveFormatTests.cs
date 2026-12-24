using System.Reflection;
using PulseOffice.Settings;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round373KeptSaveFormatTests
{
    public class AskingSettings : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.ReturnType == typeof(bool) ? true : null;
    }

    [Fact]
    public async Task Keeping_the_office_format_is_not_asked_again_for_the_same_document()
    {
        var kept = new KeptSaveFormats(new DocumentWorkspace());
        var prompt = new SaveFormatPrompt(null!, DispatchProxy.Create<ISettingsService, AskingSettings>(),
            new DocumentFormatFamily(new FixedDefaultSaveFormat(false)), null!, null!, new UnattendedOpening(), new FixedDefaultSaveFormat(false), kept);
        kept.Keep("/x/deck.pptx");

        Assert.Equal(SaveFormatChoice.KeepCurrent, await prompt.AskAsync("/x/deck.pptx", new PulseOffice.Formats.FidelityReport([]), TestContext.Current.CancellationToken));
        Assert.False(kept.Kept("/x/other.pptx"));
    }
}
