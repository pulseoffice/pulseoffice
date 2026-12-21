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
            targetMethod?.Name switch
            {
                "get_Kind" => DatabaseProviderKind.Odbc,
                "TestConnectionAsync" => Task.FromResult(new ConnectionTestResult(false, "no driver")),
                _ => null,
            };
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

    private sealed class OneConnection : IConnectionDirectory
    {
        private readonly List<ConnectionDescriptor> _all = [];
        public IReadOnlyList<ConnectionDescriptor> All => _all;
        public ConnectionDescriptor? Find(string id) => _all.Find(known => known.Id == id);
        public Task<bool> SaveAsync(ConnectionDescriptor connection, string? secret, CancellationToken ct = default)
        {
            _all.Clear();
            _all.Add(connection);
            return Task.FromResult(true);
        }

        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public Task A_test_asks_for_a_name_and_its_message_stays_below_the_buttons() => session.Session.Dispatch(async () =>
    {
        var providers = new DatabaseProviderRegistry();
        providers.Register(System.Reflection.DispatchProxy.Create<IDatabaseProvider, OdbcOnly>());
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var view = new ConnectionManagerView(new OneConnection(), providers, texts, dataSources: new TwoSources());
        var window = new Window { Width = 700, Height = 500, Content = view };
        window.Show();
        var test = view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, texts["data.connections.test"]));

        test.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var outcome = view.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == texts["data.connections.nameNeeded"]);

        view.GetVisualDescendants().OfType<TextBox>().First().Text = "w22";
        test.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.False(test.IsEnabled);
        Assert.Equal(texts["data.connections.testing"], outcome.Text);
        for (var turn = 0; turn < 200 && !test.IsEnabled; turn++) await Task.Delay(5);
        Assert.Contains("no driver", outcome.Text);

        outcome.Text = string.Concat(Enumerable.Repeat("A long driver message. ", 40));
        window.UpdateLayout();
        var buttonBottom = Avalonia.VisualExtensions.TranslatePoint(test, new Avalonia.Point(0, test.Bounds.Height), view)!.Value.Y;
        var messageTop = Avalonia.VisualExtensions.TranslatePoint(outcome, default, view)!.Value.Y;
        Assert.True(messageTop >= buttonBottom, $"{messageTop} {buttonBottom}");
        window.Close();
    }, CancellationToken.None);
}
