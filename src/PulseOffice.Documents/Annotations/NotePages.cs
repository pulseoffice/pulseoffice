namespace PulseOffice.Documents.Annotations;

public interface INotePages
{
    IReadOnlyDictionary<string, int> SlotsOnPage(TextDocument document);
}

public sealed class UnknownNotePages : INotePages
{
    private readonly Dictionary<string, int> _none = [];

    public IReadOnlyDictionary<string, int> SlotsOnPage(TextDocument document) => _none;
}
