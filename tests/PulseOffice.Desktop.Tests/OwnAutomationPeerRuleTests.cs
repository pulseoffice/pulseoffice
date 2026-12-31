using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia.Automation;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class OwnAutomationPeerRuleTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_view_with_a_peer_of_its_own_keeps_the_role_of_that_peer() => headless.Session.Dispatch(() =>
    {
        RuntimeHelpers.RunClassConstructor(typeof(PulseTheme).TypeHandle);
        var assemblies = Directory.EnumerateFiles(AppContext.BaseDirectory, "PulseOffice.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => !name!.Contains("Tests", StringComparison.Ordinal) && (name.Contains("UI", StringComparison.Ordinal) || name.Contains("Shell", StringComparison.Ordinal) || name.Contains("Editor", StringComparison.Ordinal)))
            .Select(name => Assembly.Load(name!));
        var views = assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(UserControl))
                && type.GetMethod("OnCreateAutomationPeer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is not null)
            .ToList();
        foreach (var view in views) RuntimeHelpers.RunClassConstructor(view.TypeHandle);

        Assert.NotEmpty(views);
        Assert.Empty(views.Where(view => AutomationProperties.ControlTypeOverrideProperty.GetDefaultValue(view) is not null).Select(view => view.Name));
    }, CancellationToken.None);
}
