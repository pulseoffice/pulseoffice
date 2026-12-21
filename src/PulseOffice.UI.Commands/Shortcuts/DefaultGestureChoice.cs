namespace PulseOffice.UI.Commands.Shortcuts;

public interface IDefaultGestureChoice
{
    string? Choose(CommandDefinition command);
}

public sealed class PcDefaultGestureChoice : IDefaultGestureChoice
{
    public string? Choose(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.DefaultGesture;
    }
}

public sealed class MacDefaultGestureChoice : IDefaultGestureChoice
{
    public string? Choose(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.MacGesture is { } own ? own.Length == 0 ? null : own : command.DefaultGesture;
    }
}
