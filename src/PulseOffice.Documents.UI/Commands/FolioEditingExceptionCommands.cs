using PulseOffice.Documents.Protection;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioEditingExceptionCommands(IActiveFolioContext context, IEditingExceptions exceptions, IStatusBarService status, ITextCatalog texts) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.protect.editingException") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.ReadOnly() && !editor.Document.Protection.IsActive
                && (editor.HasSelection || exceptions.Around(editor.Document, editor.Caret) is not null),
            Execute = (_, _) =>
            {
                if (Editor is not { } editor) return Task.CompletedTask;
                if (!editor.HasSelection && exceptions.Around(editor.Document, editor.Caret) is { } existing)
                {
                    editor.Change(() => exceptions.Remove(editor.Document, editor.History, existing));
                    status.Report(texts["folio.protect.exceptionRemoved"]);
                }
                else if (editor.HasSelection)
                {
                    var range = editor.Selection;
                    editor.Change(() => exceptions.Add(editor.Document, editor.History, range));
                    status.Report(texts["folio.protect.exceptionAdded"]);
                }
                return Task.CompletedTask;
            },
        },
    ];
}
