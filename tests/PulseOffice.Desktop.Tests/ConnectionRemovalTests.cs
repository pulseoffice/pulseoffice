using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PulseOffice.Data;
using PulseOffice.Data.UI;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ConnectionRemovalTests(HeadlessDesktopSession session)
{
    private sealed class OneConnection : IConnectionDirectory
    {
        private readonly List<ConnectionDescriptor> _all = [new() { Id = "sales", DisplayName = "Sales", Provider = DatabaseProviderKind.Odbc, ConnectionString = "DSN=Sales" }];

        public IReadOnlyList<ConnectionDescriptor> All => _all;

        public ConnectionDescriptor? Find(string id) => _all.Find(each => each.Id == id);

        public Task<bool> SaveAsync(ConnectionDescriptor connection, string? secret, CancellationToken ct = default) => Task.FromResult(true);

        public Task RemoveAsync(string id, CancellationToken ct = default)
        {
            _all.RemoveAll(each => each.Id == id);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public Task Removing_a_connection_takes_a_second_click_and_can_be_cancelled() => session.Session.Dispatch(() =>
    {
        var providers = new DatabaseProviderRegistry();
        providers.Register(System.Reflection.DispatchProxy.Create<IDatabaseProvider, ConnectionEditorDsnPickerTests.OdbcOnly>());
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var connections = new OneConnection();
        var view = new ConnectionManagerView(connections, providers, texts);
        var window = new Window { Width = 900, Height = 700, Content = view };
        window.Show();
        view.GetVisualDescendants().OfType<ListBox>().First().SelectedIndex = 0;
        var label = texts["data.connections.remove"];
        Button[] Visible() => [.. view.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && Labelled(button, label))];
        void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
        }

        Click(Assert.Single(Visible()));
        Assert.Single(connections.All);
        Assert.Equal(2, Visible().Length);
        Click(view.GetVisualDescendants().OfType<Button>().First(button => button.IsEffectivelyVisible && Labelled(button, texts["prompt.cancel"])));
        Assert.Single(Visible());
        Assert.Single(connections.All);

        var ask = Assert.Single(Visible());
        Click(ask);
        Click(Visible().Single(button => !ReferenceEquals(button, ask)));
        Assert.Empty(connections.All);
        window.Close();
    }, CancellationToken.None);

    private static bool Labelled(Button button, string label) =>
        button.Content as string == label || button.GetLogicalDescendants().OfType<TextBlock>().Any(text => text.Text == label);
}
