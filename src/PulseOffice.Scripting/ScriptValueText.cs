using System.Globalization;

namespace PulseOffice.Scripting;

public interface IScriptValueText
{
    string Of(object? value);
}

public sealed class ScriptValueText(IScriptExecutionPermissions run) : IScriptValueText
{
    public string Of(object? value) => value switch
    {
        null => string.Empty,
        bool flag => run.Language == ScriptLanguage.JavaScript ? (flag ? "true" : "false") : (flag ? "True" : "False"),
        double number => number.ToString("0.############", CultureInfo.CurrentCulture),
        string text => text,
        System.Collections.IEnumerable list => string.Join(", ", list.Cast<object?>().Select(Of)),
        _ => value.ToString() ?? string.Empty,
    };
}
