namespace PulseOffice.Document.Embedding;

public interface IAlternativeTextCheck
{
    bool Missing(EmbeddedObject content);
}

public sealed class AlternativeTextCheck : IAlternativeTextCheck
{
    public bool Missing(EmbeddedObject content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.Kind != EmbeddedObjectKind.FormControl && string.IsNullOrWhiteSpace(content.Description) && string.IsNullOrWhiteSpace(content.Title);
    }
}
