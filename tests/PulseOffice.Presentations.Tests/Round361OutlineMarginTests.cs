using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round361OutlineMarginTests
{
    [Fact]
    public void Outline_levels_drawing_and_master_styles_share_one_margin_per_level()
    {
        var levels = new OutlineLevelFormats();
        var paragraph = new TextParagraph("x") { Bullet = true, FontSize = 24, MarginLeft = 50 };

        for (var level = 0; level < levels.LevelCount; level++)
        {
            var moved = levels.AtLevel(paragraph, level);
            Assert.Null(moved.MarginLeft);
            Assert.Equal(levels.MarginPoints(level), moved.EffectiveMarginLeft);
            Assert.Equal(level * TextParagraph.LevelStepPoints + TextParagraph.BulletHangingPoints, levels.MarginPoints(level));
        }
    }
}
