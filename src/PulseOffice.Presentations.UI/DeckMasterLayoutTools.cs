using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckMasterLayoutTools(DeckViewState state, IDeckViewHost host)
{
    private static readonly (PlaceholderRole Role, string Key)[] Roles =
    [
        (PlaceholderRole.Body, "deck.master.placeholder.content"),
        (PlaceholderRole.Text, "deck.master.placeholder.text"),
        (PlaceholderRole.Picture, "deck.master.placeholder.picture"),
        (PlaceholderRole.Title, "deck.master.placeholder.title"),
        (PlaceholderRole.Subtitle, "deck.master.placeholder.subtitle"),
    ];

    private ITextCatalog Texts => state.Texts;

    private DeckActions Actions => state.Actions;

    public MasterLayoutToolBar Build(SlideMaster master, SlideLayoutTemplate layout, DeckMasterSurface surface, SlideView canvas, Func<int> placeholderIndex)
    {
        var writable = !Actions.IsReadOnly;
        var insert = new Button { Content = Texts["deck.master.insertPlaceholder"], IsEnabled = writable, VerticalAlignment = VerticalAlignment.Center };
        var menu = new MenuFlyout();
        foreach (var (role, key) in Roles)
        {
            var item = new MenuItem { Header = Texts[key] };
            item.Click += (_, _) => Actions.Layouts.AddPlaceholder(master, layout.Id, role);
            menu.Items.Add(item);
        }
        insert.Flyout = menu;

        var remove = new Button { Content = Texts["deck.master.deleteSelected"], IsEnabled = false, VerticalAlignment = VerticalAlignment.Center };
        var bar = new MasterLayoutToolBar(remove, () => Delete(master, layout, surface, canvas, placeholderIndex), () => placeholderIndex() >= 0 || Selected(surface, canvas) is not null);
        remove.Click += (_, _) => bar.DeleteSelected();

        var added = new Button { Content = Texts["deck.master.newLayout"], IsEnabled = writable, VerticalAlignment = VerticalAlignment.Center };
        added.Click += (_, _) =>
        {
            if (Actions.Layouts.NewLayout(master, Texts.Format("deck.master.newLayoutName", master.Layouts.Count + 1)) is { } created)
            {
                state.MasterLayoutId = created.Id;
                state.MasterPlaceholderIndex = null;
                state.MasterSelectedObjectId = null;
                host.RefreshMode();
            }
        };

        var hide = new CheckBox { Content = Texts["deck.master.hideBackgroundGraphics"], IsChecked = layout.HideMasterObjects, IsEnabled = writable, VerticalAlignment = VerticalAlignment.Center };
        hide.IsCheckedChanged += (_, _) => Actions.Layouts.SetHideMasterObjects(master, layout.Id, hide.IsChecked == true);

        var scopes = new[]
        {
            new DeckNamedChoice<MasterObjectScope>(MasterObjectScope.Layout, Texts["deck.master.scope.layout"]),
            new DeckNamedChoice<MasterObjectScope>(MasterObjectScope.Master, Texts["deck.master.scope.master"]),
        };
        var scope = new ComboBox { ItemsSource = scopes, SelectedItem = scopes.First(choice => choice.Value == state.MasterObjectScope), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(scope, Texts["deck.master.insertOn"]);
        scope.SelectionChanged += (_, _) =>
        {
            if (scope.SelectedItem is DeckNamedChoice<MasterObjectScope> { Value: var chosen } && chosen != state.MasterObjectScope)
            {
                state.MasterObjectScope = chosen;
                host.RefreshMode();
            }
        };
        var label = new TextBlock { Text = Texts["deck.master.insertOn"], VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, PulseOffice.UI.Theming.Palette.Keys.TextSecondary);

        bar.Bar = new StackPanel { Orientation = Orientation.Horizontal, Children = { insert, remove, added, hide, label, scope } }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        return bar;
    }

    private SlideElement? Selected(DeckMasterSurface surface, SlideView canvas) =>
        canvas.SelectedElement is { } chosen && surface.Owns(chosen.Id) ? chosen : null;

    private bool Delete(SlideMaster master, SlideLayoutTemplate layout, DeckMasterSurface surface, SlideView canvas, Func<int> placeholderIndex)
    {
        if (Actions.IsReadOnly) return false;
        if (Selected(surface, canvas) is { } chosen)
        {
            state.MasterSelectedObjectId = null;
            surface.Remove(chosen.Id);
            return true;
        }
        if (placeholderIndex() is var index && index >= 0)
        {
            state.MasterPlaceholderIndex = null;
            Actions.Layouts.RemovePlaceholder(master, layout.Id, index);
            return true;
        }
        return false;
    }
}

internal sealed class MasterLayoutToolBar(Button remove, Func<bool> delete, Func<bool> deletable)
{
    public Control Bar { get; set; } = new Panel();

    public bool DeleteSelected() => delete();

    public void Refresh() => remove.IsEnabled = deletable();
}
