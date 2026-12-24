using System.Text.Json.Nodes;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class CommentsFacade(
    ISheetScriptDispatcher dispatcher,
    IActiveSheetContext context,
    IScriptSheetEdits edits,
    IScriptReferences references,
    IScriptProtection protection,
    IScriptModelDescription description,
    PulseOffice.Foundation.Identity.IUserIdentity identity) : ScriptFacade(dispatcher)
{
    private const int MaximumText = 32_000;

    public int Count => Read(() => Sheet()?.Comments.Count ?? 0);

    public string List() => Read(() =>
    {
        if (Sheet() is not { } sheet) return "[]";
        var list = new JsonArray();
        foreach (var (address, comment) in sheet.Comments.OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column))
            list.Add(Entry(address, comment));
        return list.ToJsonString();
    });

    public string Thread(string reference) => Read(() =>
    {
        var address = references.Address(reference);
        return Sheet() is { } sheet && sheet.Comments.TryGetValue(address, out var comment) ? Entry(address, comment).ToJsonString() : "null";
    });

    public bool Add(string reference, string text) => Edit("AddComment", reference, (sheet, address) =>
    {
        sheet.Comments[address] = new CellComment { Text = Fitting(text), Author = identity.Name };
        return true;
    });

    public bool Reply(string reference, string text) => Edit("ReplyComment", reference, (sheet, address) =>
    {
        var comment = Existing(sheet, address);
        sheet.Comments[address] = comment with { Replies = [.. comment.Replies, new CommentReply { Text = Fitting(text), Author = identity.Name }] };
        return true;
    });

    public bool Resolve(string reference, bool resolved) => Edit("ResolveComment", reference, (sheet, address) =>
    {
        var comment = Existing(sheet, address);
        if (comment.IsResolved == resolved) return false;
        sheet.Comments[address] = comment with { IsResolved = resolved };
        return true;
    });

    public bool Show(string reference, bool visible) => Edit("ShowComment", reference, (sheet, address) =>
    {
        var comment = Existing(sheet, address);
        if (comment.IsAlwaysVisible == visible) return false;
        sheet.Comments[address] = comment with { IsAlwaysVisible = visible };
        return true;
    });

    public bool Remove(string reference) => Edit("RemoveComment", reference, (sheet, address) => sheet.Comments.Remove(address));

    public int RemoveAll() => Write(() => edits.Record("RemoveComments", () =>
    {
        if (Sheet() is not { } sheet) return 0;
        foreach (var address in sheet.Comments.Keys) protection.Cells(CellRange.Single(address));
        var count = sheet.Comments.Count;
        sheet.Comments.Clear();
        context.RequestRefresh();
        return count;
    }, removed => removed > 0));

    private bool Edit(string label, string reference, Func<Worksheet, CellAddress, bool> change) => Write(() => edits.Record(label, () =>
    {
        var address = references.Address(reference);
        protection.Cells(CellRange.Single(address));
        if (Sheet() is not { } sheet) return false;
        var changed = change(sheet, address);
        if (changed) context.RequestRefresh();
        return changed;
    }, done => done));

    private JsonObject Entry(CellAddress address, CellComment comment)
    {
        var node = description.Describe(comment) as JsonObject ?? [];
        node["Reference"] = address.ToA1();
        return node;
    }

    private CellComment Existing(Worksheet sheet, CellAddress address) =>
        sheet.Comments.TryGetValue(address, out var comment)
            ? comment
            : throw new ArgumentException($"The cell {address.ToA1()} has no comment.", "reference");

    private string Fitting(string? text) =>
        text is { Length: > 0 and <= MaximumText } ? text : throw new ArgumentException($"Give a comment text of 1 to {MaximumText} characters.", nameof(text));

    private Worksheet? Sheet() => context.Workbook is { } workbook ? workbook.Sheets[context.SheetIndex] : null;
}
