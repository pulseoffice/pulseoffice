using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI;

public sealed class SheetTabStrip : TabStrip<Worksheet>
{
    public SheetTabStrip()
    {
        this.Sized(SheetTabStrip.HeightProperty, m => m.ControlHeight);
        ClipToBounds = true;
    }

    public event EventHandler<int>? SheetChosen;

    public event EventHandler<int>? RenameRequested;

    public event EventHandler<int>? MenuRequested;

    public event EventHandler<(int From, int To)>? MoveRequested;

    public void Reorder(int from, int to) => Reordered(from, to);

    public int Selected => SelectedIndex;

    public IReadOnlySet<int> Grouped
    {
        get;
        set
        {
            field = value ?? new HashSet<int>();
            InvalidateVisual();
        }
    } = new HashSet<int>();

    public int Neighbour(int step)
    {
        for (var index = SelectedIndex + step; index >= 0 && index < Items.Count; index += step)
            if (Visible(Items[index])) return index;
        return -1;
    }

    public void StepSheet(int step)
    {
        if (Neighbour(step) is var index and >= 0) SheetChosen?.Invoke(this, index);
    }

    protected override TabGeometry Geometry =>
        new(0, Metrics.SpacingLarge - Metrics.SpacingSmall, Metrics.SpacingSmall / 2, Metrics.FontSize);

    public void Show(IReadOnlyList<Worksheet> sheets, int selected) => Present(sheets, selected);

    protected override string Title(Worksheet item) => item.Name;

    protected override bool Visible(Worksheet item) => !item.IsHidden;

    protected override void DrawTab(DrawingContext context, Worksheet item, Rect bounds, FormattedText text, bool selected, bool hovered)
    {
        var shape = new RoundedRect(bounds.Deflate(new Thickness(0, 2, 0, 0)), new CornerRadius(Metrics.Radius, Metrics.Radius, 0, 0));

        var grouped = !selected && Grouped.Count > 1 && Grouped.Any(index => index < Items.Count && ReferenceEquals(Items[index], item));
        if (selected || grouped) context.DrawRectangle(Themed(Palette.Keys.Surface, Brushes.White), new Pen(Themed(Palette.Keys.Border, Brushes.Gray), 1), shape);
        else if (hovered) context.DrawRectangle(Themed(Palette.Keys.Hover, Brushes.Transparent), null, shape);

        if (item.TabColorHex is { } hex && Color.TryParse(hex, out var colour))
        {
            var bar = Metrics.SpacingSmall - 1;
            context.FillRectangle(new SolidColorBrush(colour), new Rect(bounds.X + bar, bounds.Bottom - bar, bounds.Width - bar * 2, bar));
        }

        text.SetForegroundBrush(selected || grouped
            ? this.FindResource("PulseAccentText") as IBrush ?? Brushes.SteelBlue
            : Themed(Palette.Keys.TextSecondary, Brushes.Gray));
        context.DrawText(text, new Point(bounds.X + Geometry.Padding, bounds.Y + (bounds.Height - text.Height) / 2));
    }

    protected override bool Mirrored =>
        SelectedIndex >= 0 && SelectedIndex < Items.Count && Items[SelectedIndex].RightToLeft;

    protected override bool CanReorder => true;

    protected override void Reordered(int from, int to) => MoveRequested?.Invoke(this, (from, to));

    protected override void Chosen(int index, Worksheet item) => SheetChosen?.Invoke(this, index);

    protected override void SecondaryPressed(int index, Worksheet item) => MenuRequested?.Invoke(this, index);

    protected override void DoubleTappedOn(int index, Worksheet item) => RenameRequested?.Invoke(this, index);
}
