using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class DeckSectionHeaders(DeckActions actions, ITextCatalog texts, SlideStripLayout folding, Presentation deck)
{
    private sealed record Entry(SlideSectionHeader Header, Control Control);

    private sealed record EntryKey(SlideSectionHeader Header, bool Folded, int Count);

    private SlideSectionHeader? _refocus;

    private Dictionary<EntryKey, Entry> _entries = [];
    private Dictionary<EntryKey, Entry> _next = [];

    public void Begin() => _next = [];

    public Control For(SlideSectionHeader header)
    {
        var folded = folding.IsFolded(header);
        var key = new EntryKey(header, folded, folded && header.StartSlide is { } start ? actions.Sections.SlidesIn(start) : 0);
        var entry = _entries.TryGetValue(key, out var kept) ? kept : new Entry(header, Build(header));
        _next[key] = entry;
        if (Equals(_refocus, header))
        {
            _refocus = null;
            var control = entry.Control;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => control.Focus(NavigationMethod.Tab));
        }
        return entry.Control;
    }

    public void End() => _entries = _next;

    public EmptySection? EmptyAt(Visual root, Point position) =>
        _entries.Values
            .Where(entry => entry.Header.Empty is not null && entry.Control.IsVisible)
            .FirstOrDefault(entry => entry.Control.TranslatePoint(default, root) is { } origin
                && new Rect(origin, entry.Control.Bounds.Size).Contains(position))?.Header.Empty;

    public Control? ControlOf(EmptySection section) =>
        _entries.Values.FirstOrDefault(entry => Equals(entry.Header.Empty, section))?.Control;

    public bool DropInto(Slide slide, Visual root, Point position)
    {
        if (EmptyAt(root, position) is not { } section) return false;
        actions.MoveSlideIntoSection(slide, section);
        return true;
    }

    private Control Build(SlideSectionHeader section)
    {
        var label = new TextBlock
        {
            Text = !section.IsEmpty && folding.IsFolded(section) && section.StartSlide is { } start
                ? string.Format(System.Globalization.CultureInfo.CurrentCulture, texts["deck.section.foldedCount"], section.Name.ToUpperInvariant(), actions.Sections.SlidesIn(start))
                : section.Name.ToUpperInvariant(),
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.6,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, section.IsEmpty ? Palette.Keys.TextDisabled : Palette.Keys.TextSecondary);

        var row = new DockPanel { LastChildFill = true };
        if (!section.IsEmpty)
        {
            var folded = folding.IsFolded(section);
            var chevron = new Button
            {
                Content = new IconView(folded ? InterfaceGlyphs.ChevronRight : InterfaceGlyphs.ChevronDown, m => m.IconSize - 6)
                    .Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
                Padding = new Thickness(2),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
            }.Sized(Button.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall / 2, 0));
            Avalonia.Automation.AutomationProperties.SetName(chevron,
                texts[folded ? "deck.section.expand" : "deck.section.collapse"]);
            ToolTip.SetTip(chevron, texts[folded ? "deck.section.expand" : "deck.section.collapse"]);
            chevron.Click += (_, e) => { folding.Toggle(section); e.Handled = true; };
            DockPanel.SetDock(chevron, Dock.Left);
            row.Children.Add(chevron);
        }
        row.Children.Add(label);

        var header = new Border
        {
            Child = row,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall))
            .Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised);
        Avalonia.Automation.AutomationProperties.SetName(header, section.Name);

        header.DoubleTapped += (_, _) => Rename(section, header, row);
        header.ContextMenu = Menu(section, header, row);
        Keyboard(section, header, row);
        return header;
    }

    private void Keyboard(SlideSectionHeader section, Border header, Control row)
    {
        header.Focusable = true;
        header.IsTabStop = true;
        header.Themed(Border.BorderBrushProperty, AccentService.FocusRingKey);
        header.GotFocus += (_, _) => header.BorderThickness = new Thickness(2);
        header.LostFocus += (_, _) => header.BorderThickness = default;
        header.PointerPressed += (_, _) => header.Focus();
        header.KeyDown += (_, e) =>
        {
            var folded = !section.IsEmpty && folding.IsFolded(section);
            switch (e.Key)
            {
                case Key.Left when !section.IsEmpty && !folded:
                case Key.Right when folded:
                case Key.Space when !section.IsEmpty:
                    _refocus = section;
                    folding.Toggle(section);
                    break;
                case Key.Enter or Key.F2:
                    Rename(section, header, row);
                    break;
                case Key.F10 when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                case Key.Apps:
                    header.ContextMenu?.Open(header);
                    break;
                default:
                    return;
            }
            e.Handled = true;
        };
    }

    private ContextMenu Menu(SlideSectionHeader section, Border header, Control content)
    {
        var rename = new MenuItem { Header = texts["command.deck.section.rename.title"] };
        rename.Click += (_, _) => Rename(section, header, content);
        var remove = new MenuItem { Header = texts["command.deck.section.remove.title"] };
        remove.Click += (_, _) => Remove(section);
        var up = new MenuItem { Header = texts["command.deck.section.moveUp.title"] };
        up.Click += (_, _) => actions.Sections.Move(actions.Sections.IndexOf(section), -1);
        var down = new MenuItem { Header = texts["command.deck.section.moveDown.title"] };
        down.Click += (_, _) => actions.Sections.Move(actions.Sections.IndexOf(section), 1);
        var removeAll = new MenuItem { Header = texts["command.deck.section.removeWithSlides.title"] };
        removeAll.Click += (_, _) => { if (section.StartSlide is { } first) actions.Sections.RemoveWithSlides(first); };
        var collapseAll = new MenuItem { Header = texts["deck.section.collapseAll"] };
        collapseAll.Click += (_, _) => folding.FoldAll(deck);
        var expandAll = new MenuItem { Header = texts["deck.section.expandAll"] };
        expandAll.Click += (_, _) => folding.UnfoldAll();
        var menu = new ContextMenu();
        menu.Opening += (_, _) =>
        {
            var index = actions.Sections.IndexOf(section);
            up.IsEnabled = actions.Sections.CanMove(index, -1);
            down.IsEnabled = actions.Sections.CanMove(index, 1);
            removeAll.IsEnabled = section.StartSlide is { } first && actions.Sections.CanRemoveWithSlides(first);
        };
        menu.Items.Add(rename);
        menu.Items.Add(remove);
        menu.Items.Add(removeAll);
        menu.Items.Add(new Separator());
        menu.Items.Add(up);
        menu.Items.Add(down);
        menu.Items.Add(new Separator());
        menu.Items.Add(collapseAll);
        menu.Items.Add(expandAll);
        return menu;
    }

    private void Remove(SlideSectionHeader section)
    {
        if (section.Empty is { } empty) actions.RemoveEmptySection(empty);
        else if (section.StartSlide is { } slide) actions.SetSection(slide, null);
    }

    private void Commit(SlideSectionHeader section, string name)
    {
        if (section.Empty is { } empty) actions.RenameEmptySection(empty, name);
        else if (section.StartSlide is { } slide) actions.SetSection(slide, name);
    }

    private void Rename(SlideSectionHeader section, Border header, Control content)
    {
        var box = new TextBox
        {
            Text = section.Name,
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBox.PaddingProperty, m => new Thickness(m.SpacingSmall, 2));

        var finished = false;

        void Finish(bool commit)
        {
            if (finished) return;
            finished = true;
            var name = box.Text?.Trim();
            header.Child = content;
            if (commit && !string.IsNullOrEmpty(name) && name != section.Name) Commit(section, name);
        }

        box.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter) { Finish(true); e.Handled = true; }
            else if (e.Key == Key.Escape) { Finish(false); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) => Finish(true);

        header.Child = box;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { box.Focus(); box.SelectAll(); });
    }
}
