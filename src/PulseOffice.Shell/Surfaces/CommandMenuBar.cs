using Avalonia.Controls;

namespace PulseOffice.Shell.Surfaces;

public sealed class CommandMenuBar : Menu, PulseOffice.UI.Controls.Text.ITextEditingCompanion
{
    protected override Type StyleKeyOverride => typeof(Menu);
}
