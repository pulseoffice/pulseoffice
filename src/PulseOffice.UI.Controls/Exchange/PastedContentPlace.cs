using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.UI.Controls.Exchange;

public interface IPastedContentPlace
{
    ModuleKind Module { get; }

    ObjectPlace? Current();
}

public sealed class PastedContentPlace(ModuleKind module, Func<ObjectPlace?> current) : IPastedContentPlace
{
    public ModuleKind Module => module;

    public ObjectPlace? Current() => current();
}
