using PulseOffice.Localization;
using PulseOffice.UI.Controls.Prompts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round371ProtectionPasswordFieldsTests
{
    private static readonly TextCatalog Texts = new(UiLanguage.English);

    [Fact]
    public void Setting_a_password_asks_it_twice_and_lifting_asks_the_current_one()
    {
        var fields = new ProtectionPasswordFields(Texts);

        var setting = fields.For(false).OfType<TextField>().ToList();
        var lifting = Assert.Single(fields.For(true).OfType<TextField>());

        Assert.Equal(2, setting.Count);
        Assert.All(setting, field => Assert.True(field.Secret));
        Assert.NotNull(setting[1].Problem!(new Dictionary<string, object> { ["password"] = "abc", ["confirm"] = "abd" }));
        Assert.Null(setting[1].Problem!(new Dictionary<string, object> { ["password"] = "abc", ["confirm"] = "abc" }));
        Assert.Equal(Texts["protect.password.current"], lifting.Label);
    }
}
