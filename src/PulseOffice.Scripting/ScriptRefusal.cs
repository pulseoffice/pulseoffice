namespace PulseOffice.Scripting;

public interface IScriptRefusal
{
    ScriptMessage Refusal { get; }
}

public static class ScriptRefusals
{
    public const string SandboxKey = "macro.refusal.sandbox";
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
        [SandboxKey, EmptyNameKey, OutsideKey, InvalidNameKey, FileTypeKey, LinkKey, UnsafeKey, ReferenceKey, RangeKey, ColourKey];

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
