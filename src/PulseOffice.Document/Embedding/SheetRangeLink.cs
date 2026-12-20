namespace PulseOffice.Document.Embedding;

public sealed record SheetRangeLink(string Source, string Sheet, string Range)
{
    public bool IsComplete => Source.Length > 0 && Sheet.Length > 0 && Range.Length > 0;
}
