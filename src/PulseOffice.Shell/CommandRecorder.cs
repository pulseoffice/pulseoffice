using PulseOffice.UI.Commands;

namespace PulseOffice.Shell;

public interface ICommandRecorder
{
    bool IsRecording { get; }

    void Start();

    RecordedCommands Stop();

    void Note(CommandDefinition command);

    void NoteCall(object model, ScriptCallStep call);

    event EventHandler? Changed;
}

public interface IScriptableCommandPolicy
{
    bool Allows(CommandId command);

    bool Allows(CommandDefinition command);
}

public sealed class ScriptableCommandPolicy : IScriptableCommandPolicy
{
    private static readonly string[] Outside =
    [
        ".file.", ".export", ".send", ".mail", ".bluetooth", ".print", ".scan", ".remote", ".external",
        ".openObject", ".media", ".macro", ".script", ".recordMacro", ".signature", ".sign", ".share",
        ".quit", ".close", ".browser", ".online", ".link", ".insert.image",
        ".data.refresh", ".database.refresh", ".providerRefresh", ".data.provider", ".xmlSource",
        "updateLinks", ".updateAll", ".mailMerge", ".hyperlink.open",
    ];

    public bool Allows(CommandId command)
    {
        var value = command.Value?.Trim();
        if (string.IsNullOrEmpty(value)) return false;
        return !Outside.Any(part => value.Contains(part, StringComparison.OrdinalIgnoreCase));
    }

    public bool Allows(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return !command.OutsideHistory && !command.RunsDocumentQueries && Allows(command.Id);
    }
}

public abstract record RecordedStep;

public sealed record CommandStep(CommandId Command) : RecordedStep;

public sealed record ScriptCallStep(string Target, string Method, IReadOnlyList<object> Arguments, bool AppendsText = false) : RecordedStep;

public sealed record RecordedCommands(OpenDocument? Owner, IReadOnlyList<RecordedStep> Steps)
{
    public IReadOnlyList<CommandId> Commands => [.. Steps.OfType<CommandStep>().Select(step => step.Command)];
}

public sealed class CommandRecorder : ICommandRecorder
{
    private readonly IScriptableCommandPolicy policy;
    private readonly IDocumentWorkspace workspace;
    private readonly List<RecordedStep> _recorded = [];
    private OpenDocument? _owner;

    public CommandRecorder(IScriptableCommandPolicy policy, IDocumentWorkspace workspace)
    {
        this.policy = policy;
        this.workspace = workspace;
        workspace.DocumentClosed += OnDocumentClosed;
    }

    private void OnDocumentClosed(object? sender, OpenDocument document)
    {
        if (!IsRecording || !ReferenceEquals(document, _owner)) return;
        IsRecording = false;
        _recorded.Clear();
        _owner = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool IsRecording { get; private set; }

    public event EventHandler? Changed;

    public void Start()
    {
        _recorded.Clear();
        _owner = workspace.Active;
        IsRecording = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public RecordedCommands Stop()
    {
        IsRecording = false;
        var recorded = new RecordedCommands(_owner, [.. _recorded]);
        _recorded.Clear();
        _owner = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return recorded;
    }

    public void Note(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (IsRecording && ReferenceEquals(workspace.Active, _owner) && policy.Allows(command)) _recorded.Add(new CommandStep(command.Id));
    }

    public void NoteCall(object model, ScriptCallStep call)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(call);
        if (!IsRecording || _owner is null || !ReferenceEquals(_owner.Model, model)) return;

        if (call.AppendsText && _recorded.Count > 0 && _recorded[^1] is ScriptCallStep { AppendsText: true } last
            && last.Target == call.Target && last.Method == call.Method && last.Arguments is [string before] && call.Arguments is [string after])
        {
            _recorded[^1] = last with { Arguments = [before + after] };
            return;
        }

        _recorded.Add(call);
    }
}

public interface IMacroScriptWriter
{
    string Write(IReadOnlyList<RecordedStep> steps);
}

public sealed class JavaScriptMacroWriter : IMacroScriptWriter
{
    public string Write(IReadOnlyList<RecordedStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return string.Concat(steps.Select(Line));
    }

    private static string Line(RecordedStep step) => step switch
    {
        CommandStep command => $"app.Run({Quoted(command.Command.Value)});\n",
        ScriptCallStep call => $"{call.Target}.{call.Method}({string.Join(", ", call.Arguments.Select(Literal))});\n",
        _ => string.Empty,
    };

    private static string Literal(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        double number => number.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        _ => Quoted(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty),
    };

    private static string Quoted(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal) + "\"";
}
