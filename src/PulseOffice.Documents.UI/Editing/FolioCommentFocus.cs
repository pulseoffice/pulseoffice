namespace PulseOffice.Documents.UI.Editing;

public interface IFolioCommentFocus
{
    string? Reply { get; set; }
}

public sealed class FolioCommentFocus : IFolioCommentFocus
{
    public string? Reply { get; set; }
}
