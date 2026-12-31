using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shortcuts;

public sealed class ShortcutAssignmentView : UserControl
{
    private readonly ShortcutEditorServices _services;
    private readonly KeyCaptureBox _capture;
    private readonly Button _remove = new();
    private readonly Button _restore = new();
    private readonly Border _message = new();
    private readonly TextBlock _messageText = new();
    private readonly Button _reassign = new();
    private readonly Button _keep = new();
    private readonly EventHandler _refresh;

    private ShortcutDraft _draft;
    private GestureChord? _pending;
    private string? _shown;

    public ShortcutAssignmentView(ShortcutEditorServices services, ShortcutDraft draft, bool offersDefault, bool narrow = false)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _draft = draft ?? throw new ArgumentNullException(nameof(draft));
        _refresh = (_, _) => Refresh();
        _draft.Changed += _refresh;
        _capture = new KeyCaptureBox(services.Capture, services.Notation, Texts["shortcuts.editor.capture"], Texts["shortcuts.editor.capturing"], Texts["shortcuts.editor.shortcut"]);
        _capture.Captured += (_, chord) => Propose(chord);
        _capture.CaptureCancelled += (_, _) => CaptureCancelled?.Invoke(this, EventArgs.Empty);
        if (narrow) ToolTip.SetTip(_capture, Texts["shortcuts.editor.capture"]);

        Content = CaptureRow(offersDefault);
        BuildMessage(narrow);
        Refresh();
    }

    public event EventHandler? CaptureCancelled;

    public Control Message => _message;

    private ITextCatalog Texts => _services.Texts;

    public void Use(ShortcutDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        _draft.Changed -= _refresh;
        _draft = draft;
        _draft.Changed += _refresh;
        Refresh();
    }

    public void Show(string? id)
    {
        if (id != _shown) ClearMessage();
        _shown = id;
        Refresh();
    }

    public void Fail(string text)
    {
        _pending = null;
        ShowMessage(text, Palette.Keys.Danger, offerReassign: false);
    }

    public void Warn(string text) => ShowMessage(text, Palette.Keys.Warning, offerReassign: false);

    public void ClearMessage()
    {
        _pending = null;
        _message.IsVisible = false;
    }

    public string Describe(IReadOnlyList<ShortcutEntry> entries) =>
        string.Join(", ", entries.Select(entry => $"«{entry.Title}» ({_services.Categories.ModuleTitle(entry.Module)})"));

    private Grid CaptureRow(bool offersDefault)
    {
        Quiet(_remove, Texts["shortcuts.editor.remove"], () =>
        {
            ClearMessage();
            if (_shown is { } id) _draft.Remove(id);
        });
        Quiet(_restore, Texts["shortcuts.editor.restore"], () =>
        {
            ClearMessage();
            if (_shown is { } id) _draft.RestoreDefault(id);
        });
        _restore.IsVisible = offersDefault;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { _remove, _restore } }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        Grid.SetColumn(actions, 1);
        row.Children.Add(_capture);
        row.Children.Add(actions);
        return row;
    }

    private void BuildMessage(bool narrow)
    {
        _messageText.TextWrapping = TextWrapping.Wrap;
        _messageText.VerticalAlignment = VerticalAlignment.Center;
        _messageText.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 1);
        _messageText.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        Quiet(_keep, Texts["shortcuts.editor.keep"], ClearMessage);
        Quiet(_reassign, Texts["shortcuts.editor.reassign"], Reassign);
        _reassign.Classes.Add("dialogPrimary");

        var actions = new WrapPanel { Children = { _keep, _reassign } }
            .Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall)
            .Sized(WrapPanel.MarginProperty, m => narrow ? new Thickness(0, m.SpacingSmall, 0, 0) : new Thickness(m.SpacingSmall, 0, 0, 0));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        if (narrow) Grid.SetRow(actions, 1);
        else Grid.SetColumn(actions, 1);
        row.Children.Add(_messageText);
        row.Children.Add(actions);

        _message.Child = row;
        _message.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        _message.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _message.Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        _message.BorderThickness = new Thickness(1);
        _message.IsVisible = false;
        Avalonia.Automation.AutomationProperties.SetLiveSetting(_messageText, Avalonia.Automation.AutomationLiveSetting.Polite);
    }

    private void Refresh()
    {
        var known = _shown is { } id && _draft.Entries.Any(entry => entry.Id == id) ? id : null;
        IsEnabled = known is not null;
        var gesture = known is null ? null : _draft.GestureOf(known);
        _capture.Show(gesture);
        _remove.IsEnabled = gesture is not null;
        _restore.IsEnabled = known is not null && _draft.IsCustomized(known);

        if (known is not null && !_message.IsVisible && _draft.ConflictsOf(known) is { Count: > 0 } conflicts)
            Warn(Texts.Format("shortcuts.editor.conflictExisting", _services.Notation.Display(gesture), Describe(conflicts)));
    }

    private void Propose(GestureChord chord)
    {
        if (_shown is not { } id) return;

        var check = _draft.Check(id, chord);
        var shown = _services.Notation.Display(chord);

        switch (check.Problem)
        {
            case ChordProblem.NeedsModifier:
                Fail(Texts.Format("shortcuts.editor.needsModifier", shown));
                return;
            case ChordProblem.Reserved:
                Fail(Texts.Format("shortcuts.editor.reserved", shown));
                return;
        }

        if (check.Conflicts.Count > 0)
        {
            _pending = chord;
            ShowMessage(Texts.Format("shortcuts.editor.conflict", shown, Describe(check.Conflicts)), Palette.Keys.Warning, offerReassign: true);
            return;
        }

        ClearMessage();
        _draft.Assign(id, chord, reassign: false);
        if (check.Shadowed.Count > 0)
            ShowMessage(Texts.Format("shortcuts.editor.shadows", shown, Describe(check.Shadowed)), Palette.Keys.Info, offerReassign: false);
        _capture.Focus();
    }

    private void Reassign()
    {
        if (_shown is not { } id || _pending is not { } chord) return;
        ClearMessage();
        _draft.Assign(id, chord, reassign: true);
    }

    private void ShowMessage(string text, string colour, bool offerReassign)
    {
        _messageText.Text = text;
        _message.Themed(Border.BorderBrushProperty, colour);
        _message.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        _reassign.IsVisible = offerReassign;
        _keep.IsVisible = offerReassign;
        _message.IsVisible = true;
    }

    private void Quiet(Button button, string label, Action run)
    {
        button.Content = label;
        button.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        button.Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.VerticalAlignment = VerticalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.Click += (_, _) => run();
    }
}
