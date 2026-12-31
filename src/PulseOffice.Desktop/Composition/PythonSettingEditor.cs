using System.Runtime.CompilerServices;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Settings;

namespace PulseOffice.Desktop.Composition;

public sealed class PythonSettingEditor(ScriptEngineFactory engines) : ISettingEditor
{
    public bool Handles(SettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Key == ShellSettingKeys.PythonEnvironment;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public SettingField Create(SettingEditorContext context) => engines.EnvironmentField(context);
}
