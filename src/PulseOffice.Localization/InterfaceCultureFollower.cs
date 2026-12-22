using System.Globalization;

namespace PulseOffice.Localization;

public interface IInterfaceCultureFollower
{
    void Start();
}

public interface IInterfaceThreadCulture
{
    void Apply(CultureInfo culture);
}

public sealed class CurrentThreadCulture : IInterfaceThreadCulture
{
    public void Apply(CultureInfo culture) => CultureInfo.CurrentCulture = culture;
}

public sealed class InterfaceCultureFollower(IInterfaceCulture culture, ITextCatalog texts, IInterfaceThreadCulture thread) : IInterfaceCultureFollower
{
    public void Start()
    {
        Apply();
        texts.LanguageChanged += (_, _) => Apply();
    }

    private void Apply()
    {
        var chosen = culture.Culture;
        CultureInfo.DefaultThreadCurrentCulture = chosen;
        CultureInfo.CurrentCulture = chosen;
        thread.Apply(chosen);
    }
}
