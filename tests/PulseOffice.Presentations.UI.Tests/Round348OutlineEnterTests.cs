using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348OutlineEnterTests
{
    [Fact]
    public void Enter_after_a_bullet_keeps_its_level()
    {
        var text = "Title\n\t\tPoint";
        var (broken, caret) = new OutlineLineBreak().Break(text, text.Length, text.Length, text.Length);

        Assert.Equal("Title\n\t\tPoint\n\t\t", broken);
        Assert.Equal(broken.Length, caret);
        Assert.Equal(2, Assert.Single(new PulseOffice.Presentations.DeckOutlineText().Parse(broken + "Next")).Body[1].Level + 1);
    }

    [Fact]
    public void Enter_on_a_title_starts_a_new_title_and_body_lines_get_bullets()
    {
        var (broken, _) = new OutlineLineBreak().Break("Title", 5, 5, 5);

        Assert.Equal("Title\n", broken);
        Assert.Equal([7], new OutlineBodies().Of("Title\n\tPoint\n\t").Select(line => line.Content));
    }
}
