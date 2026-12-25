using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Text;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell.Surfaces;

public sealed class CommandSurfaceFactory(
    CommandRegistry registry,
    RibbonProjection ribbon,
    CommandExecutor executor,
    IDocumentWorkspace workspace,
    IMenuPlanner planner,
    PulseOffice.UI.Controls.Text.ITextEditingRouter textEditing)
    : PulseOffice.UI.Controls.Services.IContextMenuFactory
{
    public ContextMenu? Build(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        var context = workspace.Context;
        var nodes = registry.BuildContextMenu(context, root);

        if (nodes.Count == 0) return null;

        var menu = new ContextMenu();

        foreach (var group in nodes.SelectMany(node => node.Children))
        {
            var leaves = group.Children
                .Where(child => child.Command is not null)
                .Select(child => Entry(child, context))
                .OfType<MenuEntry>()
                .Select(BuildMenuItem)
                .ToList();

            var submenus = group.Children
                .Where(child => child.Command is null)
                .Select(child => Entry(child, context))
                .OfType<MenuEntry>()
                .Select(BuildMenuItem)
                .ToList();

            if (leaves.Count == 0 && submenus.Count == 0) continue;

            if (menu.Items.Count > 0) menu.Items.Add(new Separator());

            menu.Items.Add(GroupHeader(group.Segment));

            foreach (var item in leaves) menu.Items.Add(item);
            foreach (var item in submenus) menu.Items.Add(item);
        }

        return menu.Items.Count == 0 ? null : menu;
    }

    public bool Open(string root, Control host, Action? closed = null, IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice>? leading = null) =>
        Show(root, host, null, closed, leading ?? []);

    public bool OpenAt(string root, Control host, Avalonia.Rect anchor, Action? closed = null, IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice>? leading = null) =>
        Show(root, host, anchor, closed, leading ?? []);

    private bool Show(string root, Control host, Avalonia.Rect? anchor, Action? closed, IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice> leading)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (Blocked?.Invoke() == true) return false;
        if (Build(root) is not { } menu)
        {
            if (leading.Count == 0) return false;
            menu = new ContextMenu();
        }
        Lead(menu, leading);

        if (anchor is { } rect)
        {
            menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
            menu.PlacementRect = rect;
        }
        else menu.Placement = PlacementMode.Pointer;
        menu.SetValue(Avalonia.Controls.Primitives.TemplatedControl.FontWeightProperty, Avalonia.Media.FontWeight.Normal);
        menu.SetValue(TextBlock.TextAlignmentProperty, Avalonia.Media.TextAlignment.Start);
        host.ContextMenu = menu;
        var window = TopLevel.GetTopLevel(host);
        void Dismiss(object? sender, KeyEventArgs e)
        {
            if (!menu.IsOpen || e.Source is Avalonia.Visual source && menu.IsVisualAncestorOf(source)) return;
            if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
            menu.Close();
            e.Handled = e.Key == Key.Escape;
        }
        window?.AddHandler(InputElement.KeyDownEvent, Dismiss, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        menu.Closed += (_, _) =>
        {
            window?.RemoveHandler(InputElement.KeyDownEvent, Dismiss);
            if (ReferenceEquals(host.ContextMenu, menu)) host.ContextMenu = null;
            closed?.Invoke();
        };
        menu.Open(host);
        if (anchor is not null)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => FirstItem(menu)?.Focus(NavigationMethod.Directional), Avalonia.Threading.DispatcherPriority.Loaded);
        return true;
    }

    private void Lead(ContextMenu menu, IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice> leading)
    {
        if (leading.Count == 0) return;
        if (menu.Items.Count > 0) menu.Items.Insert(0, new Separator());
        for (var index = leading.Count - 1; index >= 0; index--)
        {
            var choice = leading[index];
            var item = new MenuItem { Header = choice.Title, FontWeight = Avalonia.Media.FontWeight.SemiBold };
            item.Click += (_, _) => choice.Run();
            menu.Items.Insert(0, item);
        }
    }

    private MenuItem? FirstItem(ContextMenu menu) =>
        menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled && item.Focusable && item.IsVisible);

    public IReadOnlyList<MenuEntry> MenuTree(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [.. registry.BuildMenu(context).Where(HasLeaf).Select(node => Group(node, context))];
    }

    private MenuEntry Group(CommandNode node, CommandContext context) =>
        new(node.Segment, null, null, Suspended?.Invoke() != true, null, null, new Lazy<IReadOnlyList<MenuBlock>>(() => Blocks(node, context)));

    private IReadOnlyList<MenuBlock> Blocks(CommandNode node, CommandContext context) =>
    [
        .. planner.Blocks(node)
            .Select(block => new MenuBlock(block.Title, [.. block.Nodes.Select(child => Entry(child, context)).OfType<MenuEntry>()]))
            .Where(block => block.Entries.Count > 0),
    ];

    private MenuEntry? Entry(CommandNode node, CommandContext context)
    {
        if (node.Command is not { } command)
        {
            var group = Group(node, context);
            return group.Blocks.Count == 0 ? null : group;
        }

        var enabled = Available(command, context);
        return new MenuEntry(
            command.TitleKeyWhen is null ? node.Segment : registry.TitleOf(command, context),
            command,
            command.DefaultGesture,
            enabled,
            Checked(command, context, enabled),
            registry.DescriptionOf(command),
            null);
    }

    public Menu BuildMenu(CommandContext context)
    {
        var menu = new CommandMenuBar();

        foreach (var entry in MenuTree(context))
            menu.Items.Add(BuildTopLevel(entry));

        return menu;
    }

    private MenuItem BuildTopLevel(MenuEntry entry)
    {
        var top = new MenuItem { Header = entry.Title };
        top.Items.Add(new MenuItem { IsVisible = false });
        var filled = false;
        top.SubmenuOpened += (_, e) =>
        {
            if (filled || !ReferenceEquals(e.Source, top)) return;
            filled = true;
            top.Items.Clear();
            FillItems(top.Items, entry.Blocks);
        };
        return top;
    }

    private bool HasLeaf(CommandNode node) =>
        node.Command is not null || planner.Blocks(node).Any(block => block.Nodes.Any(HasLeaf));

    private void FillItems(Avalonia.Controls.ItemCollection items, IReadOnlyList<MenuBlock> blocks)
    {
        foreach (var block in blocks)
        {
            if (items.Count > 0) items.Add(new Separator());

            if (block.Title is { Length: > 0 } title) items.Add(GroupHeader(title));

            foreach (var entry in block.Entries) items.Add(BuildMenuItem(entry));
        }
    }

    public void FillNativeMenu(NativeMenu menu, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(menu);

        menu.Items.Clear();

        foreach (var entry in MenuTree(context))
        {
            var submenu = new NativeMenu();
            FillNativeItems(submenu, entry.Blocks);
            if (submenu.Items.Count > 0) menu.Items.Add(new NativeMenuItem(entry.Title) { Menu = submenu, IsEnabled = entry.IsEnabled });
        }
    }

    private void FillNativeItems(NativeMenu menu, IReadOnlyList<MenuBlock> blocks)
    {
        foreach (var block in blocks)
        {
            if (menu.Items.Count > 0) menu.Items.Add(new NativeMenuItemSeparator());

            foreach (var entry in block.Entries) menu.Items.Add(BuildNativeMenuItem(entry));
        }
    }

    public RibbonModel BuildRibbon(CommandContext context) => ribbon.Build(context);

    public Func<bool>? Blocked { get; set; }

    public Func<bool>? Suspended { get; set; }

    private bool Available(CommandDefinition command, CommandContext context) =>
        Suspended?.Invoke() != true && command.IsOffered(context);

    public void Execute(CommandDefinition command, CommandContext context)
    {
        if (Blocked?.Invoke() == true || (!command.IsApplicable(context) && command.IsChosen(context))) return;
        executor.Execute(command, context);
    }

    public CommandDefinition? FindCommand(string id) => registry.Find(new CommandId(id));

    public string GestureText(string id, CommandContext context) =>
        PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Parse(registry.EffectiveGesture(new CommandId(id), context))?.Display() ?? string.Empty;

    private static Control GroupHeader(string title)
    {
        var header = Heading(title);
        Avalonia.Automation.AutomationProperties.SetName(header, title);
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(header, Avalonia.Automation.Peers.AutomationControlType.Separator);
        return header;
    }

    private static MenuItem Heading(string title) => new()
    {
        Focusable = false,
        IsHitTestVisible = false,
        IsTabStop = false,
        Header = new Border
        {
            Padding = new Avalonia.Thickness(0, 6, 12, 3),
            Child = new TextBlock
            {
                Text = HeadingCase.Capitals(title),
                LetterSpacing = 0.6,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        },
    };

    private static bool? Checked(CommandDefinition command, CommandContext context, bool enabled) =>
        command.CheckedWhen is { } check ? enabled && check(context) : null;

    public void Invoke(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!textEditing.TryRoute(command.DefaultGesture)) Execute(command, workspace.Context);
    }

    private MenuItem BuildMenuItem(MenuEntry entry)
    {
        if (entry.Command is not { } command)
        {
            var group = new MenuItem { Header = entry.Title, IsEnabled = entry.IsEnabled };
            FillItems(group.Items, entry.Blocks);
            return group;
        }

        var leaf = new MenuItem
        {
            Header = entry.Title,
            InputGesture = ParseGesture(entry.Gesture),
            IsEnabled = entry.IsEnabled,
        };
        if (entry.IsChecked is { } isChecked)
        {
            leaf.ToggleType = MenuItemToggleType.CheckBox;
            leaf.IsChecked = isChecked;
        }

        leaf.Click += (_, _) => Invoke(command);
        if (entry.Description is { } description) ToolTip.SetTip(leaf, description);
        return leaf;
    }

    private NativeMenuItem BuildNativeMenuItem(MenuEntry entry)
    {
        if (entry.Command is not { } command)
        {
            var submenu = new NativeMenu();
            FillNativeItems(submenu, entry.Blocks);
            return new NativeMenuItem(entry.Title) { Menu = submenu, IsEnabled = entry.IsEnabled };
        }

        var leaf = new NativeMenuItem(entry.Title)
        {
            Gesture = NativeGesture(ParseGesture(entry.Gesture)),
            IsEnabled = entry.IsEnabled,
        };
        if (entry.IsChecked is { } isChecked)
        {
            leaf.ToggleType = MenuItemToggleType.CheckBox;
            leaf.IsChecked = isChecked;
        }

        leaf.Click += (_, _) => Invoke(command);
        return leaf;
    }

    private static KeyGesture? NativeGesture(KeyGesture? gesture) =>
        gesture is null || gesture.KeyModifiers != KeyModifiers.None || gesture.Key is >= Key.F1 and <= Key.F24
            ? gesture
            : null;

    private static KeyGesture? ParseGesture(string? gesture) =>
        PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Parse(gesture) is { } parsed
            ? new KeyGesture(parsed.Key, parsed.Modifiers)
            : null;
}
