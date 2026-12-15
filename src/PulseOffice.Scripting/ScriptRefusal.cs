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

    public static readonly IReadOnlyList<string> Keys =
        [SandboxKey, EmptyNameKey, OutsideKey, InvalidNameKey, FileTypeKey, LinkKey, UnsafeKey];

    public static ScriptMessage? In(Exception? failure)
    {
        for (var current = failure; current is not null; current = current.InnerException)
            if (current is IScriptRefusal refusal) return refusal.Refusal;
        return null;
    }
}
