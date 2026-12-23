using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public abstract class FolioCommandSet(IActiveFolioContext context)
{
    protected IActiveFolioContext Context => context;

    protected FolioEditor? Editor => context.Target?.Editor;

    protected CommandDefinition Prototype(string id) => new()
    {
        Id = new CommandId(id),
        Module = ModuleKind.Documents,
        RequiredState = DocumentState.DocumentOpen,
        Execute = (_, _) => Task.CompletedTask,
    };

    protected CommandDefinition Editing(string id) =>
        Prototype(id) with
        {
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked(),
            UnavailableReasonKeyWhen = _ => Editor is { } editor && editor.Gate.FormBlocks() ? FormsOnlyReason : null,
        };

    protected const string FormsOnlyReason = "folio.protect.formsOnly.unavailable";

    protected CommandDefinition Structure(string id) =>
        Editing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && !editor.Gate.FormsOnly(),
            UnavailableReasonKeyWhen = _ => Editor is { } editor && editor.Gate.FormsOnly() ? FormsOnlyReason : null,
        };

    protected CommandDefinition ParagraphEditing(string id) =>
        Editing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked(),
            UnavailableReasonKeyWhen = _ => Editor is { } editor && editor.Gate.FormsOnly() && editor.Gate.ParagraphLocked() ? FormsOnlyReason : null,
        };

    protected CommandDefinition Annotating(string id) =>
        Prototype(id) with
        {
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Editor is { } editor && editor.Gate.CanComment(),
        };

    protected CommandDefinition Viewing(string id) =>
        Prototype(id) with
        {
            EnabledWhen = _ => Editor is not null,
        };

    protected CommandDefinition Option(string id, Func<int> current, Action<int> set, IReadOnlyList<double> presets, double minimum, double maximum, Action valueNeeded) =>
        Viewing(id) with
        {
            Surface = CommandSurface.Ribbon,
            RibbonControl = new NumberBoxSpec(() => current(), presets, minimum, maximum) { Width = 56 },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is double value) set((int)Math.Round(value));
                else valueNeeded();
                return Task.CompletedTask;
            },
        };

    protected CommandDefinition EditingOption(CommandDefinition option) =>
        option with
        {
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = ctx => Editor is { } editor && !editor.Gate.ContentLocked() && (option.EnabledWhen?.Invoke(ctx) ?? true),
        };

    protected sealed class OptionFeedback(IStatusBarService status, ITextCatalog texts)
    {
        public void ValueNeeded() => status.Report(texts["folio.option.valueNeeded"], NotificationSeverity.Warning);

        public void Refuse(string key) => status.Report(texts[key], NotificationSeverity.Warning);
    }

    protected CommandDefinition Action(CommandDefinition definition, Action<FolioEditor> run) =>
        definition with
        {
            Execute = (_, _) =>
            {
                if (Editor is { } editor) run(editor);
                return Task.CompletedTask;
            },
        };
}
