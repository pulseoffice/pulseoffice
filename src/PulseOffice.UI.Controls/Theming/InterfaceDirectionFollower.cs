using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Theming;

public interface IInterfaceDirectionFollower
{
    void Start();
}

public sealed class InterfaceDirectionFollower(IInterfaceDirection direction, ITextCatalog texts) : IInterfaceDirectionFollower
{
    public void Start()
    {
        Apply();
        texts.LanguageChanged += (_, _) => Apply();
    }

    private void Apply() => direction.Use(texts.Language.Tag);
}
