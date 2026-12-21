using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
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
                .Select(child => BuildMenuItem(child, context))
                .OfType<MenuItem>()
                .ToList();

            var submenus = group.Children
                .Where(child => child.Command is null)
                .Select(child => BuildMenuItem(child, context))
                .OfType<MenuItem>()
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
        menu.SetValue(TextBlock.TextAlignmentProperty, Avalonia.Media.TextAlignment.Left);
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

    public Menu BuildMenu(CommandContext context)
    {
        var menu = new CommandMenuBar();

        foreach (var node in registry.BuildMenu(context))
            if (BuildTopLevel(node, context) is { } item)
                menu.Items.Add(item);

        return menu;
    }

    private MenuItem? BuildTopLevel(CommandNode node, CommandContext context)
    {
        if (!HasLeaf(node)) return null;

        var top = new MenuItem { Header = node.Segment };
        top.Items.Add(new MenuItem { IsVisible = false });
        var filled = false;
        top.SubmenuOpened += (_, e) =>
        {
            if (filled || !ReferenceEquals(e.Source, top)) return;
            filled = true;
            top.Items.Clear();
            FillItems(top.Items, node, context);
        };
        return top;
    }

    private bool HasLeaf(CommandNode node) =>
        node.Command is not null || planner.Blocks(node).Any(block => block.Nodes.Any(HasLeaf));

    private void FillItems(Avalonia.Controls.ItemCollection items, CommandNode node, CommandContext context)
    {
        foreach (var block in planner.Blocks(node))
        {
            var built = block.Nodes
                .Select(child => BuildMenuItem(child, context))
                .OfType<MenuItem>()
                .ToList();

            if (built.Count == 0) continue;

            if (items.Count > 0) items.Add(new Separator());

            if (block.Title is { Length: > 0 } title) items.Add(GroupHeader(title));

            foreach (var item in built) items.Add(item);
        }
    }

    public void FillNativeMenu(NativeMenu menu, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(menu);

        menu.Items.Clear();

        foreach (var node in registry.BuildMenu(context))
            if (BuildNativeTopLevel(node, context) is { } item)
                menu.Items.Add(item);
    }

    private NativeMenuItem? BuildNativeTopLevel(CommandNode node, CommandContext context)
    {
        var submenu = new NativeMenu();

        FillNativeItems(submenu, node, context);

        return submenu.Items.Count == 0 ? null : new NativeMenuItem(node.Segment) { Menu = submenu, IsEnabled = Suspended?.Invoke() != true };
    }

    private void FillNativeItems(NativeMenu menu, CommandNode node, CommandContext context)
    {
        foreach (var block in planner.Blocks(node))
        {
            var built = block.Nodes
                .Select(child => BuildNativeMenuItem(child, context))
                .OfType<NativeMenuItem>()
                .ToList();

            if (built.Count == 0) continue;

            if (menu.Items.Count > 0) menu.Items.Add(new NativeMenuItemSeparator());

            foreach (var item in built) menu.Items.Add(item);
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

    private static Control GroupHeader(string title) => new MenuItem
    {
        Focusable = false,
        IsHitTestVisible = false,
        IsTabStop = false,
        Header = new Border
        {
            Padding = new Avalonia.Thickness(0, 6, 12, 3),
            Child = new TextBlock
            {
                Text = title.ToUpperInvariant(),
                LetterSpacing = 0.6,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        },
    };

    private static bool? Checked(CommandDefinition command, CommandContext context, bool enabled) =>
        command.CheckedWhen is { } check ? enabled && check(context) : null;

    private MenuItem? BuildMenuItem(CommandNode node, CommandContext context)
    {
        if (node.Command is { } command)
        {
            var leaf = new MenuItem
            {
                Header = command.TitleKeyWhen is null ? node.Segment : registry.TitleOf(command, context),
                InputGesture = ParseGesture(command.DefaultGesture),
                IsEnabled = Available(command, context),
            };
            if (Checked(command, context, leaf.IsEnabled) is { } isChecked)
            {
                leaf.ToggleType = MenuItemToggleType.CheckBox;
                leaf.IsChecked = isChecked;
            }

            leaf.Click += (_, _) =>
            {
                if (!textEditing.TryRoute(command.DefaultGesture)) Execute(command, workspace.Context);
            };
            if (registry.DescriptionOf(command) is { } description) ToolTip.SetTip(leaf, description);
            return leaf;
        }

        var group = new MenuItem { Header = node.Segment, IsEnabled = Suspended?.Invoke() != true };

        FillItems(group.Items, node, context);

        return group.Items.Count == 0 ? null : group;
    }

    private NativeMenuItem? BuildNativeMenuItem(CommandNode node, CommandContext context)
    {
        if (node.Command is { } command)
        {
            var leaf = new NativeMenuItem(command.TitleKeyWhen is null ? node.Segment : registry.TitleOf(command, context))
            {
                Gesture = NativeGesture(ParseGesture(command.DefaultGesture)),
                IsEnabled = Available(command, context),
            };
            if (Checked(command, context, leaf.IsEnabled) is { } isChecked)
            {
                leaf.ToggleType = MenuItemToggleType.CheckBox;
                leaf.IsChecked = isChecked;
            }

            leaf.Click += (_, _) =>
            {
                if (!textEditing.TryRoute(command.DefaultGesture)) Execute(command, workspace.Context);
            };
            return leaf;
        }

        var submenu = new NativeMenu();

        FillNativeItems(submenu, node, context);

        return submenu.Items.Count == 0 ? null : new NativeMenuItem(node.Segment) { Menu = submenu, IsEnabled = Suspended?.Invoke() != true };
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
