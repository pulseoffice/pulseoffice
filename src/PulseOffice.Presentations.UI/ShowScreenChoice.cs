namespace PulseOffice.Presentations.UI;

public sealed record ShowScreenAssignment(int? Show, int? Presenter);

public interface IShowScreenChoice
{
    ShowScreenAssignment Choose(IReadOnlyList<bool> primaries, int home, int chosen, bool withPresenter);
}

public sealed class ShowScreenChoice : IShowScreenChoice
{
    public ShowScreenAssignment Choose(IReadOnlyList<bool> primaries, int home, int chosen, bool withPresenter)
    {
        ArgumentNullException.ThrowIfNull(primaries);

        var count = primaries.Count;
        int? picked = chosen >= 0 && chosen < count ? chosen : null;
        if (count < 2) return new ShowScreenAssignment(picked, null);
        if (!withPresenter) return new ShowScreenAssignment(picked ?? (home >= 0 && home < count ? home : null), null);

        var console = home >= 0 && home < count ? home : Math.Max(0, IndexOf(primaries, true));
        var show = picked ?? Others(count, console).OrderBy(index => primaries[index]).First();
        var presenter = show != console ? console : Others(count, show).OrderByDescending(index => primaries[index]).First();
        return new ShowScreenAssignment(show, presenter);
    }

    private static int IndexOf(IReadOnlyList<bool> primaries, bool value)
    {
        for (var i = 0; i < primaries.Count; i++)
            if (primaries[i] == value) return i;
        return -1;
    }

    private static IEnumerable<int> Others(int count, int except) => Enumerable.Range(0, count).Where(index => index != except);
}
