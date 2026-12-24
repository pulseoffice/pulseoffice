namespace PulseOffice.Scripting;

public interface IScriptRefusal
{
    ScriptMessage Refusal { get; }
}

public static class ScriptRefusals
{
    public const string SandboxKey = "macro.refusal.sandbox";
    public const string SandboxWriteKey = "macro.refusal.sandboxWrite";
    public const string EmptyNameKey = "macro.refusal.file.empty";
    public const string OutsideKey = "macro.refusal.file.outside";
    public const string InvalidNameKey = "macro.refusal.file.name";
    public const string FileTypeKey = "macro.refusal.file.type";
    public const string LinkKey = "macro.refusal.file.link";
    public const string UnsafeKey = "macro.refusal.file.unsafe";
    public const string ReferenceKey = "macro.refusal.reference";
    public const string RangeKey = "macro.refusal.range";
    public const string ColourKey = "macro.refusal.colour";

    public static readonly IReadOnlyList<string> Keys =
        [SandboxKey, SandboxWriteKey, EmptyNameKey, OutsideKey, InvalidNameKey, FileTypeKey, LinkKey, UnsafeKey, ReferenceKey, RangeKey, ColourKey,
            .. Enum.GetValues<ScriptCapability>().Select(CapabilityKey)];

    public static string CapabilityKey(ScriptCapability capability) =>
        "macro.capability." + char.ToLowerInvariant(capability.ToString()[0]) + capability.ToString()[1..];

    public static ScriptMessage Sandbox(ScriptCapability capability)
    {
        var operation = new ScriptMessage(CapabilityFallback(capability), CapabilityKey(capability));
        return capability is ScriptCapability.FileSystemWrite or ScriptCapability.MacroFolderWrite
            ? new ScriptMessage($"The macro is not allowed to {operation.Fallback}, because macros run in a sandbox: in the macro editor, “File writing” lets this macro write text files into the macro folder.", SandboxWriteKey, operation)
            : new ScriptMessage($"The macro is not allowed to {operation.Fallback}, because macros run in a sandbox.", SandboxKey, operation);
    }

    private static string CapabilityFallback(ScriptCapability capability) => capability switch
    {
        ScriptCapability.FileSystemRead => "read files",
        ScriptCapability.FileSystemWrite => "write files",
        ScriptCapability.MacroFolderWrite => "write files into the macro folder",
        ScriptCapability.Network => "use the network",
        ScriptCapability.LaunchProcesses => "start programs",
        _ => "connect to databases",
    };

    public static ScriptMessage? In(Exception? failure)
    {
        for (var current = failure; current is not null; current = current.InnerException)
            if (current is IScriptRefusal refusal) return refusal.Refusal;
        return null;
    }
}

public sealed class ScriptArgumentException(ScriptMessage refusal, string parameter) : ArgumentException(refusal.Fallback, parameter), IScriptRefusal
{
    public ScriptMessage Refusal { get; } = refusal;
}
