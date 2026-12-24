using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckMasterEditing
{
    Action<DeckTarget> RenameMaster(string master, string name);

    Action<DeckTarget> RenameLayout(string master, string layout, string name);

    Func<DeckTarget, string> DuplicateLayout(string master, string layout, string name);

    Action<DeckTarget> DeleteLayout(string master, string layout);

    Func<DeckTarget, int> DeleteUnusedLayouts();

    Action<DeckTarget> DeleteMaster(string master);

    Func<DeckTarget, int> DeleteUnusedMasters();

    Action<DeckTarget, Slide> ApplyLayout(string master, string layout);

    Action<DeckTarget> SetPlaceholderText(string master, string layout, string role, string text);

    Action<DeckTarget> SetPlaceholderFormat(string master, string layout, string role, bool bold, bool italic, double sizePt, string hex, string align);

    Action<DeckTarget> SetMasterBackground(string master, string hex);

    Action<DeckTarget> SetLayoutBackground(string master, string layout, string role);
}

public sealed class DeckMasterEditing(IDeckScriptArguments arguments) : IDeckMasterEditing
{
    public Action<DeckTarget> RenameMaster(string master, string name)
    {
        var renamed = arguments.Required(name, nameof(name), "The new master name is empty.");
        return target =>
        {
            var found = Master(target, master);
            if (target.Deck.Masters.Any(other => !ReferenceEquals(other, found) && string.Equals(other.Name, renamed, StringComparison.CurrentCultureIgnoreCase)))
                throw new ArgumentException($"There is already a master named '{renamed}'.", nameof(name));
            target.Actions.RenameMaster(found, renamed);
        };
    }

    public Action<DeckTarget> RenameLayout(string master, string layout, string name)
    {
        var renamed = arguments.Required(name, nameof(name), "The new layout name is empty.");
        return target =>
        {
            var found = Master(target, master);
            var template = Custom(target, found, Layout(found, layout), "renamed");
            target.Actions.Layouts.RenameLayout(found, template.Id, renamed);
        };
    }

    public Func<DeckTarget, string> DuplicateLayout(string master, string layout, string name) => target =>
    {
        var found = Master(target, master);
        var template = Layout(found, layout);
        return target.Actions.Layouts.DuplicateLayout(found, template.Id, name ?? string.Empty)?.Id
            ?? throw new InvalidOperationException("The layout could not be duplicated.");
    };

    public Action<DeckTarget> DeleteLayout(string master, string layout) => target =>
    {
        var found = Master(target, master);
        var template = Custom(target, found, Layout(found, layout), "deleted");
        var users = Users(target.Deck, found, template);
        if (users > 0)
            throw new InvalidOperationException($"Layout '{template.Name}' is used by {users} {(users == 1 ? "slide" : "slides")}: apply another layout to them first.");
        target.Actions.Layouts.DeleteLayout(found, template.Id);
    };

    public Func<DeckTarget, int> DeleteUnusedLayouts() => target =>
    {
        var unused = target.Deck.Masters
            .SelectMany(master => master.Layouts
                .Where(layout => !target.Actions.Layouts.Catalog.IsStandard(master, layout) && Users(target.Deck, master, layout) == 0)
                .Select(layout => (MasterId: master.Id, LayoutId: layout.Id)))
            .ToList();
        if (unused.Count == 0) return 0;
        using var transaction = target.Actions.History.BeginTransaction("delete-unused-layouts");
        foreach (var (masterId, layoutId) in unused)
            target.Actions.Layouts.DeleteLayout(target.Deck.MasterById(masterId), layoutId);
        return unused.Count;
    };

    public Action<DeckTarget> DeleteMaster(string master) => target =>
    {
        var found = Master(target, master);
        if (ReferenceEquals(found, target.Deck.Masters[0]))
            throw new InvalidOperationException("The first master cannot be deleted: every presentation keeps it.");
        var users = target.Deck.Slides.Count(slide => ReferenceEquals(target.Deck.MasterOf(slide), found));
        if (users > 0)
            throw new InvalidOperationException($"Master '{found.Name}' is used by {users} {(users == 1 ? "slide" : "slides")}: apply a layout of another master to them first.");
        target.Actions.Layouts.DeleteMaster(found);
    };

    public Func<DeckTarget, int> DeleteUnusedMasters() => target =>
    {
        var unused = target.Deck.Masters.Skip(1)
            .Where(master => !target.Deck.Slides.Any(slide => ReferenceEquals(target.Deck.MasterOf(slide), master)))
            .ToList();
        if (unused.Count == 0) return 0;
        using var transaction = target.Actions.History.BeginTransaction("delete-unused-masters");
        foreach (var master in unused) target.Actions.Layouts.DeleteMaster(master);
        return unused.Count;
    };

    public Action<DeckTarget, Slide> ApplyLayout(string master, string layout) => (target, slide) =>
    {
        var found = Master(target, master);
        target.Actions.Layouts.ApplyLayout(slide, found, Layout(found, layout));
    };

    public Action<DeckTarget> SetPlaceholderText(string master, string layout, string role, string text)
    {
        var kind = arguments.Parse<PlaceholderRole>(role, nameof(role));
        return Placeholder(master, layout, kind, seed => seed with { Text = text ?? string.Empty, Runs = [] });
    }

    public Action<DeckTarget> SetPlaceholderFormat(string master, string layout, string role, bool bold, bool italic, double sizePt, string hex, string align)
    {
        var kind = arguments.Parse<PlaceholderRole>(role, nameof(role));
        var size = double.IsFinite(sizePt) && sizePt >= 1 && sizePt <= 400
            ? sizePt
            : throw new ArgumentOutOfRangeException(nameof(sizePt), $"sizePt must be a font size from 1 to 400 points, not {arguments.Number(sizePt)}.");
        var color = arguments.Colour(hex, nameof(hex)) is { } rgb ? 0xFF000000u | rgb : (uint?)null;
        var alignment = string.IsNullOrEmpty(align) ? (TextAlign?)null : arguments.Parse<TextAlign>(align, nameof(align));
        return Placeholder(master, layout, kind, seed => seed with
        {
            Bold = bold,
            Italic = italic,
            FontSize = size,
            Color = color,
            ColorRole = color is null ? seed.ColorRole : null,
            Align = alignment ?? seed.Align,
            Runs = [.. seed.Runs.Select(run => run with { Bold = bold, Italic = italic, FontSize = size, Color = color ?? run.Color, ColorRole = color is null ? run.ColorRole : null })],
        });
    }

    public Action<DeckTarget> SetMasterBackground(string master, string hex)
    {
        var color = arguments.Colour(hex, nameof(hex));
        return target =>
        {
            var found = Master(target, master);
            target.Actions.ReplaceMaster(found with
            {
                BackgroundColor = color is { } rgb ? 0xFF000000u | rgb : null,
                BackgroundFill = color is null ? null : new PulseOffice.Drawing.Shapes.ShapeFill { Kind = PulseOffice.Drawing.Shapes.ShapeFillKind.Solid, ColorHex = $"#{color:X6}" },
                BackgroundImage = color is null ? found.BackgroundImage : null,
            });
        };
    }

    public Action<DeckTarget> SetLayoutBackground(string master, string layout, string role)
    {
        var background = string.IsNullOrEmpty(role) ? (ColorRole?)null : arguments.Parse<ColorRole>(role, nameof(role));
        return target =>
        {
            var found = Master(target, master);
            var template = Layout(found, layout);
            target.Actions.ReplaceMaster(new MasterEditing().WithLayoutBackground(found, template.Id, background));
        };
    }

    private Action<DeckTarget> Placeholder(string master, string layout, PlaceholderRole role, Func<TextParagraph, TextParagraph> change) => target =>
    {
        var found = Master(target, master);
        var template = Layout(found, layout);
        if (template.Placeholders.All(placeholder => placeholder.Role != role))
            throw new ArgumentException($"Layout '{template.Name}' has no {role} placeholder: Masters() lists the placeholders of every layout.", nameof(role));
        using var step = target.Actions.History.BeginTransaction("placeholder-format");
        for (var index = 0; index < template.Placeholders.Count; index++)
        {
            if (template.Placeholders[index].Role != role) continue;
            var current = target.Deck.Masters.First(candidate => string.Equals(candidate.Id, found.Id, StringComparison.Ordinal));
            target.Actions.SetPlaceholderStyle(current, template.Id, index, change);
        }
    };

    private SlideMaster Master(DeckTarget target, string master)
    {
        var masters = target.Deck.Masters;
        return masters.FirstOrDefault(candidate => string.Equals(candidate.Id, master, StringComparison.Ordinal))
            ?? masters.FirstOrDefault(candidate => string.Equals(candidate.Name, master, StringComparison.CurrentCultureIgnoreCase))
            ?? (string.IsNullOrEmpty(master) ? masters[0] : null)
            ?? throw new ArgumentException($"There is no master '{master}': use one of {string.Join(", ", masters.Select(candidate => candidate.Name))}, or an empty text for the first.", nameof(master));
    }

    private SlideLayoutTemplate Layout(SlideMaster master, string layout) =>
        master.Layouts.FirstOrDefault(candidate => string.Equals(candidate.Id, layout, StringComparison.Ordinal))
            ?? master.Layouts.FirstOrDefault(candidate => string.Equals(candidate.Name, layout, StringComparison.CurrentCultureIgnoreCase))
            ?? master.Layouts.FirstOrDefault(candidate => string.Equals(candidate.Kind.ToString(), layout, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Master '{master.Name}' has no layout '{layout}': use one of {string.Join(", ", master.Layouts.Select(candidate => candidate.Name))}.", nameof(layout));

    private SlideLayoutTemplate Custom(DeckTarget target, SlideMaster master, SlideLayoutTemplate layout, string verb) =>
        target.Actions.Layouts.Catalog.IsStandard(master, layout)
            ? throw new InvalidOperationException($"Layout '{layout.Name}' is the master's standard {layout.Kind} layout and cannot be {verb}: duplicate it first.")
            : layout;

    private int Users(Presentation deck, SlideMaster master, SlideLayoutTemplate layout) =>
        deck.Slides.Count(slide => ReferenceEquals(deck.MasterOf(slide), master) && ReferenceEquals(master.Template(slide), layout));
}
