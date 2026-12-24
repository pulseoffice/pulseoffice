using Xunit;

namespace PulseOffice.Scripting.Tests;

public sealed class Round402SandboxRefusalTests
{
    private static string Told(ScriptCapability capability) =>
        new ScriptPermissionException(capability).Refusal.Diagnostic("T").Describe(key => key switch
        {
            ScriptRefusals.SandboxKey => "vietato: {0}",
            ScriptRefusals.SandboxWriteKey => "vietato: {0}; usa Scrittura file",
            "macro.capability.network" => "rete",
            "macro.capability.macroFolderWrite" => "scrivere file",
            _ => null,
        });

    [Fact]
    public void The_refusal_names_the_operation_in_the_language_of_the_sentence()
    {
        Assert.Equal("vietato: rete", Told(ScriptCapability.Network));
    }

    [Fact]
    public void A_refused_file_write_points_to_the_file_writing_grant()
    {
        Assert.Equal("vietato: scrivere file; usa Scrittura file", Told(ScriptCapability.MacroFolderWrite));
    }

    [Fact]
    public void Every_capability_has_its_own_text_key()
    {
        foreach (var capability in Enum.GetValues<ScriptCapability>())
            Assert.Contains(ScriptRefusals.CapabilityKey(capability), ScriptRefusals.Keys);
    }
}
