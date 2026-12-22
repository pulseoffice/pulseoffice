namespace PulseOffice.UI.Controls.Links;

public enum LinkKind
{
    Web,
    Place,
    File,
    Mail,
    NewDocument,
}

public sealed record LinkPlace(string Label, string Address, string Icon)
{
    public IReadOnlyList<LinkPlace> Children { get; init; } = [];

    public bool Selectable { get; init; } = true;

    public string? ReferenceBase { get; init; }

    public string AddressFor(string reference) => ReferenceBase is null ? Address : ReferenceBase + reference.Trim();
}

public sealed record LinkRequest(string TitleKey)
{
    public string Address { get; init; } = string.Empty;

    public string? Text { get; init; }

    public bool ShowsText { get; init; } = true;

    public bool TextEditable { get; init; } = true;

    public IReadOnlyList<LinkPlace> Places { get; init; } = [];

    public Func<string, bool> AcceptsReference { get; init; } = _ => false;

    public Func<string, (LinkPlace Place, string Reference)?> TypedPlace { get; init; } = _ => null;

    public IReadOnlyList<LinkKind> Kinds { get; init; } = [LinkKind.Web, LinkKind.Place, LinkKind.File, LinkKind.Mail];

    public bool CanRemove { get; init; }

    public bool ShowsTip { get; init; }

    public string? Tip { get; init; }

    public bool ShowsFrame { get; init; }

    public string? Frame { get; init; }

    public Func<CancellationToken, Task<string?>>? CreateDocument { get; init; }

    public IReadOnlyList<LinkKind> OfferedKinds => CreateDocument is null || Kinds.Contains(LinkKind.NewDocument)
        ? Kinds
        : [.. Kinds.TakeWhile(kind => kind != LinkKind.Mail), LinkKind.NewDocument, .. Kinds.SkipWhile(kind => kind != LinkKind.Mail)];
}

public sealed record LinkChoice(LinkKind Kind, string Address, string Text)
{
    public bool Remove { get; init; }

    public string? Tip { get; init; }

    public string? Frame { get; init; }
}

public sealed record MailAddress(string To, string Subject);
