using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Scripting.Editor;

public interface IMacroCommandIds
{
    CommandId Of(ModuleKind module, string macro);

    CommandId RunCommand(ModuleKind module);

    bool TryRead(CommandId id, out ModuleKind module, [NotNullWhen(true)] out string? macro);
}

public sealed class MacroCommandIds : IMacroCommandIds
{
    private readonly IReadOnlyDictionary<ModuleKind, string> _run = new Dictionary<ModuleKind, string>
    {
        [ModuleKind.Sheets] = "ledger.macro.run",
        [ModuleKind.Documents] = "folio.macro.run",
        [ModuleKind.Presentations] = "deck.macro.run",
    };

    public CommandId RunCommand(ModuleKind module) => new(_run[module]);

    public CommandId Of(ModuleKind module, string macro) => new($"{_run[module]}.{macro}");

    public bool TryRead(CommandId id, out ModuleKind module, [NotNullWhen(true)] out string? macro)
    {
        foreach (var (candidate, run) in _run)
            if (id.Value.Length > run.Length + 1 && id.Value.StartsWith(run + ".", StringComparison.Ordinal))
            {
                (module, macro) = (candidate, id.Value[(run.Length + 1)..]);
                return true;
            }

        (module, macro) = (default, null);
        return false;
    }
}

public sealed class MacroShortcutTargets(
    Func<IEnumerable<IModuleMacroRunTarget>> targets,
    Func<IDocumentMacroLauncher> launcher,
    IMacroCommandIds ids) : IShortcutTargetSource
{
    public CommandDefinition? Create(CommandId id) =>
        ids.TryRead(id, out var module, out var macro) ? Command(id, module, macro) : null;

    public IReadOnlyList<CommandDefinition> Available() =>
        [.. targets().SelectMany(target => (target.Library?.All ?? []).Select(macro => Command(ids.Of(target.Module, macro.Name), target.Module, macro.Name)))];

    private CommandDefinition Command(CommandId id, ModuleKind module, string macro) => new()
    {
        Id = id,
        Module = module,
        IconKey = ids.RunCommand(module).Value,
        TitleOverride = macro,
        MenuPath = "tools/macros",
        IsDocumentMacro = true,
        Surface = CommandSurface.None,
        RequiredState = DocumentState.DocumentOpen,
        EnabledWhen = _ => TargetOf(module)?.Library?.Find(macro) is not null,
        Execute = (_, ct) => TargetOf(module)?.Current() is { } target ? launcher().RunAsync(target, macro, ct) : Task.CompletedTask,
    };

    private IModuleMacroRunTarget? TargetOf(ModuleKind module) => targets().FirstOrDefault(target => target.Module == module);
}

public interface IMacroShortcutField
{
    Control View { get; }

    void Show(string? macro);

    void Follow(string before, string after);
}

public interface IMacroShortcuts
{
    string? GestureOf(ModuleKind module, string macro);

    IMacroShortcutField Field(ModuleKind module);
}

public sealed class MacroShortcuts(
    CommandRegistry registry,
    IShortcutCustomization customization,
    ShortcutEditorServices editor,
    IMacroCommandIds ids) : IMacroShortcuts
{
    public string? GestureOf(ModuleKind module, string macro)
    {
        var id = ids.Of(module, macro).Value;
        return registry.All.FirstOrDefault(command => command.IsDocumentMacro && string.Equals(command.Id.Value, id, StringComparison.OrdinalIgnoreCase))?.DefaultGesture;
    }

    public IMacroShortcutField Field(ModuleKind module) => new MacroShortcutField(module, customization, editor, ids);
}

internal sealed class MacroShortcutField : IMacroShortcutField
{
    private readonly ModuleKind _module;
    private readonly IShortcutCustomization _customization;
    private readonly ShortcutEditorServices _editor;
    private readonly IMacroCommandIds _ids;
    private readonly ShortcutAssignmentView _assignment;
    private ShortcutDraft _draft;

    public MacroShortcutField(ModuleKind module, IShortcutCustomization customization, ShortcutEditorServices editor, IMacroCommandIds ids)
    {
        _module = module;
        _customization = customization;
        _editor = editor;
        _ids = ids;
        _draft = Fresh();
        _assignment = new ShortcutAssignmentView(editor, _draft, offersDefault: false, narrow: true);

        var caption = new TextBlock { Text = editor.Texts["shortcuts.editor.shortcut"] }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        View = new StackPanel { Children = { caption, _assignment, _assignment.Message } }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall / 2)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
    }

    public Control View { get; }

    public void Show(string? macro)
    {
        Renew();
        _assignment.Show(macro is null ? null : IdOf(macro));
    }

    public void Follow(string before, string after)
    {
        Renew();
        if (_draft.Entries.FirstOrDefault(entry => entry.Id == IdOf(before))?.Gesture is not { } gesture || IdOf(before) == IdOf(after)) return;
        _customization.Apply(new Dictionary<string, string?>(StringComparer.Ordinal) { [IdOf(before)] = null, [_ids.Of(_module, after).Value] = gesture });
        Renew();
    }

    private string IdOf(string macro)
    {
        var id = _ids.Of(_module, macro).Value;
        return _draft.Entries.FirstOrDefault(entry => entry.IsMacro && string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase))?.Id ?? id;
    }

    private void Renew()
    {
        _draft.Changed -= Keep;
        _draft = Fresh();
        _assignment.Use(_draft);
    }

    private ShortcutDraft Fresh()
    {
        var draft = _editor.Drafts.Create(_editor.Catalog.Entries());
        draft.Changed += Keep;
        return draft;
    }

    private void Keep(object? sender, EventArgs e)
    {
        _customization.Apply(_draft.Edits());
        Renew();
    }
}
