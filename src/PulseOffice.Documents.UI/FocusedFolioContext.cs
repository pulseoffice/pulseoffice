using Avalonia.Controls;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI;

public sealed class FocusedFolioContext : IActiveFolioContext
{
    private readonly IWindowScopedSlots<ActiveFolioContext> _slots;

    public FocusedFolioContext(IWindowScopedSlots<ActiveFolioContext> slots)
    {
        _slots = slots ?? throw new ArgumentNullException(nameof(slots));
        foreach (var slot in slots.All) slot.Changed += OnSlotChanged;
        slots.SlotCreated += (_, slot) => slot.Changed += OnSlotChanged;
        slots.SlotDropped += (_, slot) => slot.Changed -= OnSlotChanged;
        slots.SlotCreated += (_, slot) => WindowChanged?.Invoke(this, WindowOf(slot));
        slots.FocusChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public FolioTarget? Target => _slots.Current.Target;

    public Avalonia.Controls.Control? Owner => _slots.OwnerOf(_slots.Current);

    public event EventHandler? Changed;

    public IReadOnlyList<FolioWindowTarget> Windows => [.. _slots.All.Select(WindowOf)];

    public event EventHandler<FolioWindowTarget>? WindowChanged;

    private FolioWindowTarget WindowOf(ActiveFolioContext slot) => new(_slots.OwnerOf(slot), slot.Target);

    private void OnSlotChanged(object? sender, EventArgs e)
    {
        if (sender is ActiveFolioContext slot) WindowChanged?.Invoke(this, WindowOf(slot));
        if (ReferenceEquals(sender, _slots.Current)) Changed?.Invoke(this, e);
    }

    public void Attach(FolioTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        (Holding(target) ?? _slots.Current).Attach(target);
    }

    public void Attach(Control owner, FolioTarget target)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(target);
        var slot = _slots.SlotFor(owner);
        foreach (var other in _slots.All)
            if (!ReferenceEquals(other, slot) && other.Target is { } held && ReferenceEquals(held, target)) other.Detach(held);
        _slots.Own(slot, owner);
        slot.Attach(target);
    }

    public void Detach(FolioTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        foreach (var slot in _slots.All)
        {
            if (!ReferenceEquals(slot.Target, target)) continue;
            slot.Detach(target);
            _slots.Own(slot, null);
        }
    }

    private ActiveFolioContext? Holding(FolioTarget target) =>
        _slots.All.FirstOrDefault(slot => ReferenceEquals(slot.Target, target));
}
