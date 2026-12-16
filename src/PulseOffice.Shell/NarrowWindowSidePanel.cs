using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls;

namespace PulseOffice.Shell;

public sealed class NarrowWindowSidePanel(ISidePanelHost panel)
{
    public const double NarrowWidth = 1100;

    private bool _narrow;
    private bool _parked;
    private double _width = double.MaxValue;
    private ModuleKind _module = ModuleKind.Shell;

    public void Resized(double width)
    {
        _width = width;
        Settle();
    }

    public void ModuleShown(ModuleKind module)
    {
        _module = module;
        Settle();
    }

    private void Settle()
    {
        var narrow = _module == ModuleKind.Presentations && _width < NarrowWidth;
        if (narrow == _narrow) return;
        _narrow = narrow;

        if (narrow && panel.IsOpen)
        {
            _parked = true;
            panel.Close();
        }
        else if (!narrow && _parked)
        {
            _parked = false;
            if (!panel.IsOpen) panel.Toggle();
        }
    }
}
