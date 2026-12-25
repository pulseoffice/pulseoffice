using PulseOffice.Foundation.Text;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Languages;
using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.Settings;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Settings;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public sealed class InterfaceLanguageFilter(IReadOnlyList<LanguageDefinition> languages, ILanguageNames names) : IChoiceListFilter
{
    private readonly SearchFolding _folding = new();

    public IReadOnlyList<string> Filter(IReadOnlyList<string> choices, string typed)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var written = typed?.Trim() ?? string.Empty;
        if (written.Length == 0) return choices;
        var query = _folding.Query(written);
        var ranked = choices.Select(choice => (Choice: choice, Rank: Rank(choice, query))).Where(entry => entry.Rank < int.MaxValue);
        return [.. ranked.OrderBy(entry => entry.Rank).Select(entry => entry.Choice)];
    }

    private int Rank(string choice, ISearchQuery query)
    {
        var known = NamesOf(choice).ToList();
        if (known.Any(query.Begins)) return 0;
        return known.Any(query.Finds) ? 1 : int.MaxValue;
    }

    private IEnumerable<string> NamesOf(string choice)
    {
        yield return choice;
        if (languages.FirstOrDefault(language => language.NativeName == choice) is not { } known) yield break;
        yield return known.EnglishName;
        yield return known.Tag;
        if (names.Localized(known.Tag) is { } name) yield return name;
    }
}

public sealed class LanguageSettingEditor(IInterfaceLanguages languages, ILanguageNames names) : ISettingEditor
{
    public bool Handles(SettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Key == ShellSettingKeys.Language;
    }

    public SettingField Create(SettingEditorContext context) =>
        new LanguageSettingField(context, new InterfaceLanguageFilter(languages.Offered, names));
}

internal sealed class LanguageSettingField : SettingField
{
    private const string ChevronIcon = "ui.chevronDown";

    private readonly IChoiceListPopup _popup;
    private readonly Button _button;
    private readonly TextBlock _shown = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    public LanguageSettingField(SettingEditorContext context, IChoiceListFilter filter) : base(context)
    {
        _popup = new ChoiceListPopup(filter, context.Text("dictionaries.search"));
        var content = new DockPanel();
        if (context.Icons.Find(ChevronIcon) is { } chevron)
        {
            var icon = new IconView(chevron, m => m.IconOf(12)) { VerticalAlignment = VerticalAlignment.Center }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary);
            DockPanel.SetDock(icon, Dock.Right);
            content.Children.Add(icon);
        }
        content.Children.Add(_shown);
        _button = new Button
        {
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(Button.WidthProperty, m => m.Scaled(context.FieldWidth));
        _button.Click += (_, _) => Open();
    }

    public override Control View => _button;

    protected override void Show()
    {
        _shown.Text = TitleOf(Chosen());
        AutomationProperties.SetItemStatus(_button, _shown.Text);
    }

    private SettingChoice Chosen()
    {
        var current = Context.Settings.Get<string>(Definition.Key);
        return Definition.Choices.FirstOrDefault(choice => choice.Value == current) ?? Definition.Choices[0];
    }

    private string TitleOf(SettingChoice choice) => choice.Title ?? Context.Text(Definition.ChoiceKey(choice.Value));

    private void Open()
    {
        if (_popup.IsOpen)
        {
            _popup.Close();
            return;
        }
        var titles = Definition.Choices.Select(TitleOf).ToList();
        _popup.Show(_button, new Rect(_button.Bounds.Size), titles, TitleOf(Chosen()), title =>
        {
            Commit(Definition.Choices[titles.IndexOf(title)].Value);
            _button.Focus();
        }, () => _button.Focus());
    }
}
