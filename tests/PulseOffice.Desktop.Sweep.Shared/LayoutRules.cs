using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Tests;

internal sealed record LayoutFinding(string Rule, string Element, string Detail, string Path);

internal interface ILayoutRule
{
    IEnumerable<LayoutFinding> Inspect(LayoutScene scene);
}

internal static class LayoutRoles
{
    public const double Tolerance = 1.2;

    public static bool IsLineControl(this Control control) =>
        control is Button or TextBox or ComboBox or NumericUpDown && !IsMark(control) && control.TemplatedParent is null;

    private static bool IsMark(Control control) => control is CheckBox or RadioButton || control is ToggleButton && control.TemplatedParent is not null;

    public static bool IsTarget(this Control control) =>
        control.IsLineControl() || control is CheckBox or RadioButton or ListBoxItem or MenuItem or Slider;

    public static bool HasTip(this LayoutNode node) =>
        new[] { node }.Concat(node.Ancestors().Take(8)).Any(part => ToolTip.GetTip(part.Control) is not null);

    public static bool IsSingleLine(this LayoutNode node) =>
        node.Control is not TextBox { AcceptsReturn: true }
        && node.Bounds.Height <= InterfaceMetrics.GetCurrent(node.Control).ControlHeight * 1.6;

    public static string Show(this Rect rect) => FormattableString.Invariant($"{rect.X:0.#},{rect.Y:0.#} {rect.Width:0.#}x{rect.Height:0.#}");
}

internal sealed class MissingTextRule : ILayoutRule
{
    private const char MissingKeyMark = '⟦';

    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var node in scene.Nodes)
        {
            string?[] texts = [(node.Control as TextBlock)?.Text, ToolTip.GetTip(node.Control) as string, AutomationProperties.GetName(node.Control)];
            if (texts.FirstOrDefault(text => text?.Contains(MissingKeyMark, StringComparison.Ordinal) == true) is { } raw)
                yield return new LayoutFinding("missing text", node.Describe(), raw, node.Path);
        }
    }
}

internal sealed class CutTextRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var node in scene.Nodes)
        {
            if (node.Control is not TextBlock block || node.Ink.Width <= 0) continue;
            var typed = node.Ancestors().Any(parent => parent.Control is TextPresenter);
            if (typed) continue;
            if (block.TextLayout.TextLines.Any(line => line.HasCollapsed))
            {
                if (!node.HasTip()) yield return new LayoutFinding("trimmed", node.Describe(), "no tooltip", node.Path);
                continue;
            }
            var ink = node.Ink;
            var over = Math.Max(node.Reachable.X - ink.X, ink.Right - node.Reachable.Right);
            var tall = Math.Max(node.Reachable.Y - ink.Y, ink.Bottom - node.Reachable.Bottom);
            if (over > LayoutRoles.Tolerance) yield return new LayoutFinding("cut", node.Describe(), FormattableString.Invariant($"{over:0.#} px of its width"), node.Path);
            else if (tall > LayoutRoles.Tolerance + 1) yield return new LayoutFinding("cut", node.Describe(), FormattableString.Invariant($"{tall:0.#} px of its height"), node.Path);
            else if (ink.Width - node.Bounds.Width > LayoutRoles.Tolerance) yield return new LayoutFinding("spills", node.Describe(), FormattableString.Invariant($"{ink.Width - node.Bounds.Width:0.#} px wider than its place"), node.Path);
        }
    }
}

internal sealed class BrokenWordRule : ILayoutRule
{
    private const string TrailingMarks = "….:!?)»”";
    private const string ThaiLeadingVowels = "เแโใไ";
    private const string ThaiFollowingVowels = "ะาำๅ";

    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var node in scene.Nodes)
        {
            if (node.Control is not TextBlock { Text: { Length: > 0 } text } block || node.Ink.Width <= 0) continue;
            if (block.TextLayout.TextLines is not { Count: > 1 } lines || node.Ancestors().Any(parent => parent.Control is TextPresenter)) continue;
            var label = block is not AccessText && node.Ancestors().Any(parent => parent.Control is Button);
            foreach (var line in lines.Skip(1))
            {
                var start = line.FirstTextSourceIndex;
                if (start <= 0 || start >= text.Length) continue;
                if (Breaks(text[start - 1], text[start], label))
                    yield return new LayoutFinding("broken word", node.Describe(), $"after {text[..start]}", node.Path);
            }
            var last = lines[^1].FirstTextSourceIndex;
            if (last > 0 && last < text.Length && text[last..].Trim() is { Length: > 0 } rest && rest.All(TrailingMarks.Contains))
                yield return new LayoutFinding("lone mark", node.Describe(), text[last..], node.Path);
        }
    }

    private bool Breaks(char before, char after, bool label)
    {
        if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(after) is System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark) return true;
        if (ThaiLeadingVowels.Contains(before) || ThaiFollowingVowels.Contains(after)) return true;
        if (!char.IsLetter(before) || !char.IsLetter(after)) return false;
        if (IsHangul(before) && IsHangul(after)) return label;
        return !BreaksAnywhere(before) && !BreaksAnywhere(after);
    }

    private bool IsHangul(char letter) => letter is >= '\uAC00' and <= '\uD7A3';

    private bool BreaksAnywhere(char letter) => letter is >= '\u0E00' and <= '\u0EFF' or >= '\u1000' and <= '\u109F' or >= '\u1780' and <= '\u17FF' or >= '\u2E80';
}

internal sealed class CutOptionRule : ILayoutRule
{
    private const double ArrowRoom = 32;

    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var node in scene.Nodes)
        {
            if (node.Control is not ComboBox { Parent: UI.Controls.Dialogs.DialogRow, HorizontalAlignment: Avalonia.Layout.HorizontalAlignment.Stretch } choice || node.Bounds.Width <= 0) continue;
            if (choice.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(text => text.IsEffectivelyVisible && text.Text?.Length > 0) is not { TextTrimming: var trimming } shown || trimming != TextTrimming.None && !IsDialogForm(node)) continue;
            var room = choice.Bounds.Width - choice.Padding.Left - choice.Padding.Right - ArrowRoom;
            foreach (var option in choice.Items.Select(item => item is UI.Controls.DescribedChoice described ? described.Label : item as string).OfType<string>())
            {
                using var layout = new Avalonia.Media.TextFormatting.TextLayout(option, new Typeface(shown.FontFamily, shown.FontStyle, shown.FontWeight), shown.FontSize, null);
                if (layout.Width - room <= LayoutRoles.Tolerance) continue;
                yield return new LayoutFinding("cut option", node.Describe(), FormattableString.Invariant($"{option}: {layout.Width - room:0.#} px"), node.Path);
                break;
            }
        }
    }

    private bool IsDialogForm(LayoutNode node) =>
        node.Control.FindAncestorOfType<UI.Controls.FormPromptView>() is { } form && form.FindAncestorOfType<UI.Controls.SidePanelView>() is null
        && node.Ancestors().TakeWhile(parent => parent.Control != form).All(parent => parent.Control is not UI.Controls.Choices.INaturalWidth);
}

internal sealed class OutsideRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        var reported = new HashSet<LayoutNode>();
        foreach (var node in scene.Nodes.Where(node => node.Control.IsTarget() || node.Control is UI.Controls.IconView))
        {
            if (node.Bounds.Width <= 0 || node.Bounds.Height <= 0 || node.Ancestors().Any(reported.Contains)) continue;
            var over = new[]
            {
                node.Reachable.X - node.Bounds.X, node.Bounds.Right - node.Reachable.Right,
                node.Reachable.Y - node.Bounds.Y, node.Bounds.Bottom - node.Reachable.Bottom,
            }.Max();
            if (over <= LayoutRoles.Tolerance) continue;
            reported.Add(node);
            yield return new LayoutFinding("outside", node.Describe(), FormattableString.Invariant($"{over:0.#} px out of its container"), node.Path);
        }
    }
}

internal sealed class OverlapRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        var solid = scene.Nodes
            .Where(node => node.Control.IsTarget() || node.Control is TextBlock && node.Ink.Width > 0)
            .Where(node => !node.Ancestors().Any(parent => parent.Control.Classes.Contains(UI.Controls.Ribbon.RibbonKeyTips.BadgeClass)))
            .Where(node => node.Control.IsTarget() || !node.Ancestors().Any(parent => parent.Control.IsTarget()))
            .Select(node => (Node: node, Area: node.Ink.Intersect(node.Seen)))
            .Where(item => item.Area.Width > 2 && item.Area.Height > 2)
            .OrderBy(item => item.Area.Y).ToList();
        for (var first = 0; first < solid.Count; first++)
            for (var second = first + 1; second < solid.Count && solid[second].Area.Y < solid[first].Area.Bottom - 2; second++)
            {
                var (one, other) = (solid[first], solid[second]);
                var shared = one.Area.Intersect(other.Area);
                if (shared.Width <= 2.5 || shared.Height <= 2.5 || one.Node.IsInside(other.Node) || other.Node.IsInside(one.Node) || Hosts(one.Node, other.Node) || Hosts(other.Node, one.Node)) continue;
                yield return new LayoutFinding("overlap", one.Node.Describe(), $"with {other.Node.Describe()}: {shared.Show()}", one.Node.Path);
            }
    }

    private static bool Hosts(LayoutNode field, LayoutNode inner) =>
        field.Control is TextBox box && field.Bounds.Contains(inner.Bounds)
        && (inner.Bounds.X >= field.Bounds.Right - box.Padding.Right - LayoutRoles.Tolerance || inner.Bounds.Right <= field.Bounds.X + box.Padding.Left + LayoutRoles.Tolerance);
}

internal sealed class ScrollBarRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        var bars = scene.Nodes.Where(node => node.Control is ScrollBar { TemplatedParent: ScrollViewer } bar && bar.Maximum > bar.Minimum && node.Bounds.Width > 0).ToList();
        foreach (var bar in bars)
        {
            var viewer = (Control)bar.Control.TemplatedParent!;
            var covered = scene.Nodes.FirstOrDefault(node =>
                (node.Control.IsTarget() || node.Control is TextBlock && node.Ink.Width > 0)
                && node.Ancestors().Any(parent => parent.Control == viewer)
                && !node.IsInside(bar)
                && node.Ink.Intersect(node.Seen).Intersect(bar.Bounds) is { Width: > 2, Height: > 2 });
            if (covered is not null)
                yield return new LayoutFinding("under scroll bar", covered.Describe(), $"{covered.Ink.Show()} under {bar.Bounds.Show()}", bar.Path);
        }
    }
}

internal sealed class RowRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var family in scene.Nodes.Where(node => node.Parent?.Control is Panel and not Canvas).GroupBy(node => node.Parent!))
        {
            var members = family.Select(node => (Row: RowOf(node), Node: Face(scene, node))).Where(item => item.Node.Bounds is { Width: > 0, Height: > 0 }).ToList();
            foreach (var row in members.GroupBy(item => item.Row))
            {
                var line = row.Select(item => item.Node).Where(node => node.Control.IsLineControl() && node.IsSingleLine() && !node.Control.Classes.Contains("swatch")).ToList();
                for (var index = 1; index < line.Count; index++)
                {
                    if (!SameLine(line[0], line[index])) continue;
                    var difference = Math.Abs(line[0].Bounds.Height - line[index].Bounds.Height);
                    if (difference <= LayoutRoles.Tolerance) continue;
                    yield return new LayoutFinding("heights", line[index].Describe(),
                        FormattableString.Invariant($"{line[index].Bounds.Height:0.#} beside {line[0].Bounds.Height:0.#} of {line[0].Describe()}"), line[index].Path);
                    break;
                }
                var centred = row.Select(item => item.Node)
                    .Where(node => node.Control.IsLineControl() && node.IsSingleLine() || node.Control is CheckBox or RadioButton && node.IsSingleLine()
                        || node.Control is TextBlock { TextLayout.TextLines.Count: 1 } && node.Ink.Width > 0)
                    .ToList();
                if (centred.FirstOrDefault(node => node.Control.IsLineControl()) is not { } anchor) continue;
                foreach (var node in centred)
                {
                    if (node == anchor || !SameLine(anchor, node)) continue;
                    var shift = Math.Abs(node.Ink.Center.Y - anchor.Bounds.Center.Y);
                    if (shift <= 2) continue;
                    yield return new LayoutFinding("centres", node.Describe(), FormattableString.Invariant($"{shift:0.#} px off the centre of {anchor.Describe()}"), node.Path);
                    break;
                }
            }
        }
    }

    private static bool SameLine(LayoutNode one, LayoutNode other) =>
        Math.Min(one.Bounds.Bottom, other.Bounds.Bottom) - Math.Max(one.Bounds.Y, other.Bounds.Y) > Math.Min(one.Bounds.Height, other.Bounds.Height) / 2
        && (one.Bounds.Right <= other.Bounds.X + 1 || other.Bounds.Right <= one.Bounds.X + 1);

    private static object RowOf(LayoutNode node) => node.Parent!.Control switch
    {
        Grid => (Grid.GetRow(node.Control), Grid.GetRowSpan(node.Control)),
        StackPanel { Orientation: Avalonia.Layout.Orientation.Horizontal } => 0,
        DockPanel => 0,
        WrapPanel => Math.Round(node.Bounds.Y / 4),
        _ => node.Path,
    };

    private static LayoutNode Face(LayoutScene scene, LayoutNode node)
    {
        while (node.Control is Decorator or ContentPresenter or UserControl)
        {
            var children = scene.Nodes.Where(candidate => candidate.Parent == node).Take(2).ToList();
            if (children.Count != 1) break;
            node = children[0];
        }
        return node;
    }
}

internal sealed class TouchTargetRule : ILayoutRule
{
    public const double Smallest = 40;

    private const double Seam = 2;

    private const int GlyphLength = 2;

    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        foreach (var node in scene.Nodes)
        {
            if (InterfaceMetrics.GetCurrent(node.Control) != DesignTokens.For(InterfaceDensity.Touch)) continue;
            var main = node.Control is ListBoxItem or MenuItem or ComboBox or TextBox && node.Control.TemplatedParent is null
                || node.Control.IsLineControl() && node.Control.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text?.Trim().Length > GlyphLength);
            if (!main || node.Bounds.Height <= 0 || Reach(node) >= Smallest - Seam - 0.5 || node.Ancestors().Any(parent => parent.Control is UI.Controls.StatusBarView or UI.Controls.Shapes.ShapeTextEditor)) continue;
            yield return new LayoutFinding("small target", node.Describe(), FormattableString.Invariant($"{node.Bounds.Height:0.#} px high"), node.Path);
        }
    }

    private static double Reach(LayoutNode node) =>
        node.Ancestors().Take(6).Where(parent => parent.Control is Border { BorderThickness.Top: > 0 } && parent.Bounds.Height <= Smallest * 1.3)
            .Select(parent => parent.Bounds.Height).Append(node.Bounds.Height).Max();
}

internal sealed class UnreachableRule : ILayoutRule
{
    public IEnumerable<LayoutFinding> Inspect(LayoutScene scene)
    {
        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
        foreach (var node in scene.Nodes)
        {
            if (node.Control is not Button || !node.Control.IsEffectivelyEnabled || node.Bounds.Width < 4 || node.Bounds.Height < 4) continue;
            var centre = node.Bounds.Center;
            if (!node.Seen.Contains(centre) || !node.Reachable.Contains(centre)) continue;
            if (TopLevel.GetTopLevel(node.Control) is not { } top || node.Control.TranslatePoint(new Point(node.Control.Bounds.Width / 2, node.Control.Bounds.Height / 2), top) is not { } spot) continue;
            if (top.InputHitTest(spot) is not Visual hit) continue;
            if (ReferenceEquals(hit, node.Control) || node.Control.IsVisualAncestorOf(hit) || hit.IsVisualAncestorOf(node.Control)) continue;
            if (!scene.Root.IsVisualAncestorOf(hit) || !Drawn(hit)) continue;
            if (hit.FindAncestorOfType<ScrollViewer>() is { } scroller && ReferenceEquals(scroller, node.Control.FindAncestorOfType<ScrollViewer>())) continue;
            yield return new LayoutFinding("unreachable", node.Describe(), $"a click at its centre reaches {hit.GetType().Name}", node.Path);
        }
    }

    private static bool Drawn(Visual hit) =>
        hit is Control and not TextBlock and not Panel and not Decorator and not ContentPresenter and not ScrollContentPresenter and not TemplatedControl and not UI.Controls.IconView
        && hit.GetType().Namespace?.StartsWith("PulseOffice", StringComparison.Ordinal) == true;
}

internal interface IDensityGrowthRule
{
    IEnumerable<LayoutFinding> Compare(LayoutScene small, LayoutScene large);
}

internal sealed class DensityGrowthRule : IDensityGrowthRule
{
    public IEnumerable<LayoutFinding> Compare(LayoutScene small, LayoutScene large)
    {
        var before = small.Nodes.GroupBy(node => node.Path).ToDictionary(group => group.Key, group => group.First());
        foreach (var node in large.Nodes)
        {
            if (!before.TryGetValue(node.Path, out var old)) continue;
            if (node.Control is TextBlock && !node.Control.Classes.Contains("sample") && node.Ink.Width > 0 && node.FontSize <= old.FontSize)
                yield return new LayoutFinding("does not grow", node.Describe(), FormattableString.Invariant($"font {node.FontSize:0.#}"), node.Path);
            else if (node.Control is UI.Controls.IconView && node.Bounds.Width > 0 && node.Bounds.Width <= old.Bounds.Width)
                yield return new LayoutFinding("does not grow", node.Describe(), FormattableString.Invariant($"{node.Bounds.Width:0.#} px icon"), node.Path);
            else if (node.Control.IsLineControl() && node.IsSingleLine() && !small.Nodes.Any(text => text.Lines > 1 && old.Parent is { } row && text.IsInside(row)) && node.Bounds.Height <= old.Bounds.Height + 0.5 && old.Bounds.Height > 0 && old.Bounds.Height <= DesignTokens.For(InterfaceDensity.Compact).ControlHeight * 1.4)
                yield return new LayoutFinding("does not grow", node.Describe(), FormattableString.Invariant($"{node.Bounds.Height:0.#} px high"), node.Path);
        }
    }
}
