using PulseOffice.UI.Theming;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI.DataDialogs;

namespace PulseOffice.Sheets.UI;

public interface IPivotPanelTarget
{
    string? Apply(string pivotId, IReadOnlyList<PivotField> fields, PivotTableOptions options);

    string? ChangeSource(string pivotId, string reference);

    TimeSpan LastPivotTime { get; }
}

public sealed class PivotFieldPanel : UserControl
{
    private readonly LedgerDialogKit _kit;
    private readonly IPivotPanelTarget _target;
    private readonly TextBlock _note;
    private readonly CheckBox _deferred;
    private readonly IPivotUpdateCost _cost;

    public PivotFieldPanel(string pivotId, PivotLayoutModel model, LedgerDialogKit kit, IPivotPreviewer previewer, IPivotPanelTarget target, IPivotUpdateCost cost, bool startDeferred = false, string? sourceReference = null)
    {
        _cost = cost;
        PivotId = pivotId ?? throw new ArgumentNullException(nameof(pivotId));
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _target = target ?? throw new ArgumentNullException(nameof(target));

        Editor = new PivotZonesEditor(model, kit, previewer, this);
        _note = kit.Note();
        _note.IsVisible = false;
        _deferred = kit.Check("pivot.panel.deferUpdate");
        AutomationProperties.SetHelpText(_deferred, kit["pivot.panel.deferHelp"]);
        _deferred.IsCheckedChanged += (_, _) =>
        {
            if (!Deferred && Pending) Commit();
            Show();
        };
        UpdateButton = new Button { Content = kit["pivot.panel.update"], IsEnabled = false };
        UpdateButton.Classes.Add("dialogQuiet");
        AutomationProperties.SetName(UpdateButton, kit["pivot.panel.update"]);
        UpdateButton.Click += (_, _) => Commit();

        Source = new TextBox { Text = sourceReference ?? string.Empty, IsVisible = sourceReference is not null }.HoldsCode();
        AutomationProperties.SetName(Source, kit["pivot.panel.source"]);
        AutomationProperties.SetHelpText(Source, kit["pivot.panel.sourceHelp"]);
        ToolTip.SetTip(Source, kit["pivot.panel.sourceHelp"]);
        _sourceReference = sourceReference ?? string.Empty;
        Source.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            e.Handled = true;
            CommitSource();
        };
        Source.LostFocus += (_, _) => CommitSource();
        var sourceCaption = kit.Caption("pivot.panel.source");
        sourceCaption.IsVisible = Source.IsVisible;

        Settings = new PivotFieldSettingsPanel(model, kit, previewer);
        var update = new PulseOffice.UI.Controls.Panels.FillingWrapPanel { Filling = _deferred, KeepsFillingWhole = true, Children = { _deferred, UpdateButton } }
            .Sized(PulseOffice.UI.Controls.Panels.FillingWrapPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(PulseOffice.UI.Controls.Panels.FillingWrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        Content = new StackPanel
        {
            Children = { kit.Note(kit["pivot.panel.explanation"]), sourceCaption, Source, Editor.Fields, Editor.Zones, _note, update, Settings },
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(this, kit["panel.pivotFields.title"]);

        Model.Changed += (_, _) =>
        {
            Pending = true;
            if (!Deferred) Commit();
            Show();
        };
        if (startDeferred)
        {
            _deferred.IsChecked = true;
            ShowNote(kit["pivot.panel.deferredLarge"]);
        }
        Show();
    }

    public string PivotId { get; }

    public PivotLayoutModel Model { get; }

    public PivotZonesEditor Editor { get; }

    public PivotFieldSettingsPanel Settings { get; }

    public TextBox Source { get; }

    private string _sourceReference;

    public void CommitSource()
    {
        var typed = (Source.Text ?? string.Empty).Trim();
        if (!Source.IsVisible || string.Equals(typed, _sourceReference, StringComparison.Ordinal)) return;
        if (_target.ChangeSource(PivotId, typed) is { } problem)
        {
            ShowNote(problem);
            return;
        }

        _sourceReference = typed;
        _note.IsVisible = false;
    }

    public Button UpdateButton { get; }

    public bool Pending { get; private set; }

    public string Note => _note.IsVisible ? _note.Text ?? string.Empty : string.Empty;

    public bool Deferred
    {
        get => _deferred.IsChecked == true;
        set => _deferred.IsChecked = value;
    }

    public void Commit()
    {
        _note.IsVisible = false;
        if (!Model.Fields().Any(field => field.Area == PivotArea.Value))
        {
            ShowNote(_kit["pivot.needValue"]);
            return;
        }

        if (_target.Apply(PivotId, Model.Fields(), Model.Options) is { } problem)
        {
            ShowNote(problem);
            return;
        }

        Pending = false;
        if (!Deferred && _cost.Slow(_target.LastPivotTime))
        {
            _deferred.IsChecked = true;
            ShowNote(_kit["pivot.panel.deferredSlow"]);
        }
        Show();
    }

    private void ShowNote(string text)
    {
        _note.Text = text;
        _note.IsVisible = true;
        Show();
    }

    private void Show() => UpdateButton.IsEnabled = Pending;
}
