using Avalonia.Controls;
using Avalonia.VisualTree;
using PulseOffice.Data;
using PulseOffice.Data.UI;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ConnectionEditorDsnPickerTests(HeadlessDesktopSession session)
{
    public class OdbcOnly : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_Kind" ? DatabaseProviderKind.Odbc : null;
    }

    private sealed class NoConnections : IConnectionDirectory
    {
        public IReadOnlyList<ConnectionDescriptor> All => [];
        public ConnectionDescriptor? Find(string id) => null;
        public Task<bool> SaveAsync(ConnectionDescriptor connection, string? secret, CancellationToken ct = default) => Task.FromResult(true);
        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class TwoSources : IOdbcDataSources
    {
        public IReadOnlyList<OdbcDataSource> List() => [new("Sales", "Driver", false), new("Stock", "Driver", true)];
    }

    [Fact]
    public Task Choosing_a_data_source_name_fills_the_connection_string() => session.Session.Dispatch(() =>
    {
        var providers = new DatabaseProviderRegistry();
        providers.Register(System.Reflection.DispatchProxy.Create<IDatabaseProvider, OdbcOnly>());
        var view = new ConnectionManagerView(new NoConnections(), providers,
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), dataSources: new TwoSources());
        var window = new Window { Width = 900, Height = 700, Content = view };
        window.Show();

        var names = view.GetVisualDescendants().OfType<ComboBox>()
            .Single(box => box.ItemsSource is IEnumerable<string> items && items.Contains("Sales"));
        Assert.True(names.IsEffectivelyVisible);
        names.SelectedItem = "Stock";

        Assert.Contains(view.GetVisualDescendants().OfType<TextBox>(), box => box.Text == "DSN=Stock");
        window.Close();
    }, CancellationToken.None);
}
