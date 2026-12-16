using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Formatting;

public sealed record FormatEditRound(string Identity, string Field, int Round) : IUndoMergeKey
{
    public bool Continues(IUndoMergeKey previous) => previous is FormatEditRound earlier && earlier == this;

    public IUndoMergeKey Join(IUndoMergeKey previous) => this;
}

public interface IFormatEditRounds
{
    IUndoMergeKey Key(string identity, string field);

    void Close();
}

public sealed class FormatEditRounds : IFormatEditRounds
{
    private string? _identity;
    private string? _field;
    private int _round;

    public IUndoMergeKey Key(string identity, string field)
    {
        if (identity != _identity || field != _field)
        {
            _identity = identity;
            _field = field;
            _round++;
        }

        return new FormatEditRound(identity, field, _round);
    }

    public void Close()
    {
        _identity = null;
        _field = null;
    }
}
