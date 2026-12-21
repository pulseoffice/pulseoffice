using PulseOffice.Foundation.Modules;

namespace PulseOffice.UI.Commands;

public interface IPackagedObjectActivation
{
    bool Open(ModuleKind module);
}
