using Avalonia.Automation;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Data.UI;

public sealed class QueryFieldList : UserControl
{
    private readonly ITextCatalog _texts;
    private readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _note = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap, IsVisible = false };
    private readonly CheckBox _all;
    private readonly StackPanel _boxes = new() { Spacing = 2 };
    private readonly List<CheckBox> _columns = [];
    private bool _settling;

    public QueryFieldList(ITextCatalog texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _status.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _note.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _note.Text = texts["data.fields.fixed"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _all = new CheckBox { Content = texts["data.fields.all"], IsChecked = true, IsThreeState = false };
        _all.IsCheckedChanged += (_, _) =>
        {
            if (_settling) return;
            _settling = true;
            foreach (var box in _columns.Where(box => box.IsEnabled)) box.IsChecked = _all.IsChecked == true;
            _settling = false;
            Changed?.Invoke(this, EventArgs.Empty);
        };
        AutomationProperties.SetName(_boxes, texts["flow.step.fields"]);
        Content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = texts["data.fields.explanation"], TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                _status,
                _note,
                _all,
                new ScrollViewer { Content = _boxes, MaxHeight = 320 },
            },
        };
        AutomationProperties.SetName(this, texts["flow.step.fields"]);
    }

    public event EventHandler? Changed;

    public string Status
    {
        get => _status.Text ?? string.Empty;
        set
        {
            _status.Text = value;
            _status.IsVisible = value.Length > 0;
        }
    }

    public IReadOnlyList<int> Kept => [.. _columns.Select((box, index) => (box, index)).Where(pair => pair.box.IsChecked == true).Select(pair => pair.index)];

    public IReadOnlyList<CheckBox> Columns => _columns;

    public void Show(QueryResult? result, bool choosable) =>
        Show(result is null ? null : [.. result.Columns.Select(column => column.Name)], choosable);

    public void Show(IReadOnlyList<string>? names, bool choosable)
    {
        _columns.Clear();
        _boxes.Children.Clear();
        foreach (var column in names ?? [])
        {
            var name = string.IsNullOrWhiteSpace(column) ? _texts["data.fields.unnamed"] : column;
            var box = new CheckBox { Content = name, IsChecked = true, IsEnabled = choosable };
            AutomationProperties.SetName(box, name);
            box.IsCheckedChanged += (_, _) =>
            {
                if (_settling) return;
                _settling = true;
                _all.IsChecked = _columns.All(candidate => candidate.IsChecked == true);
                _settling = false;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            _columns.Add(box);
            _boxes.Children.Add(box);
        }
        _all.IsChecked = true;
        _all.IsEnabled = choosable;
        _note.IsVisible = names is not null && !choosable && names.Count > 1;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
