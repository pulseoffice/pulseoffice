using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;

namespace PulseOffice.Sheets.UI;

public enum EnterMoveDirection { Down, Right, Up, Left, None }

public readonly record struct EnterStep(bool ByRow, bool Backwards)
{
    public static EnterStep? Of(EnterMoveDirection direction, bool reversed) => direction switch
    {
        EnterMoveDirection.Down => new EnterStep(true, reversed),
        EnterMoveDirection.Up => new EnterStep(true, !reversed),
        EnterMoveDirection.Right => new EnterStep(false, reversed),
        EnterMoveDirection.Left => new EnterStep(false, !reversed),
        _ => null,
    };
}

public interface ICellEnterMove
{
    EnterMoveDirection Direction { get; }
}

public sealed class FixedCellEnterMove(EnterMoveDirection direction) : ICellEnterMove
{
    public EnterMoveDirection Direction => direction;
}

public sealed class LedgerEntrySettings : ISettingsProvider
{
    public const string EnterMove = "ledger.entry.enterMove";

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = EnterMove,
            Kind = SettingKind.Choice,
            DefaultValue = "down",
            Category = "documents/spreadsheets",
            Module = ModuleKind.Sheets,
            Choices = [new("down"), new("right"), new("up"), new("left"), new("none")],
            Keywords = ["enter", "return", "selection", "move", "spreadsheet"],
        },
    ];
}

public sealed class SettingsCellEnterMove(ISettingsService settings) : ICellEnterMove
{
    public EnterMoveDirection Direction => settings.Get<string>(LedgerEntrySettings.EnterMove) switch
    {
        "right" => EnterMoveDirection.Right,
        "up" => EnterMoveDirection.Up,
        "left" => EnterMoveDirection.Left,
        "none" => EnterMoveDirection.None,
        _ => EnterMoveDirection.Down,
    };
}
