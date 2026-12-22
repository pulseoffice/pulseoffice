using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PulseOffice.Data;
using PulseOffice.Data.UI;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round345ConnectionManagerTests(HeadlessDesktopSession session)
{
    public class SqliteOnly : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name switch
            {
                "get_Kind" => DatabaseProviderKind.Sqlite,
                "TestConnectionAsync" => Task.FromResult(new ConnectionTestResult(true, null)),
                _ => null,
            };
    }

    private sealed class Recording : IConnectionDirectory
    {
        public int Saves { get; private set; }
        public IReadOnlyList<ConnectionDescriptor> All => [];
        public ConnectionDescriptor? Find(string id) => null;

        public Task<bool> SaveAsync(ConnectionDescriptor connection, string? secret, CancellationToken ct = default)
        {
            Saves++;
            return Task.FromResult(true);
        }

        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public Task Testing_a_sqlite_connection_saves_nothing_and_hides_user_and_password() => session.Session.Dispatch(() =>
    {
        var providers = new DatabaseProviderRegistry();
        providers.Register(System.Reflection.DispatchProxy.Create<IDatabaseProvider, SqliteOnly>());
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var connections = new Recording();
        var view = new ConnectionManagerView(connections, providers, texts);
        var window = new Window { Width = 900, Height = 700, Content = view };
        window.Show();
        var boxes = view.GetVisualDescendants().OfType<TextBox>().ToList();
        boxes[0].Text = "local";
        boxes[1].Text = "Data Source=/tmp/x.db";

        Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBox>(), box => box.PasswordChar != default && box.IsEffectivelyVisible);
        view.GetVisualDescendants().OfType<Button>().First(button => Labelled(button, texts["data.connections.test"]))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(0, connections.Saves);
        window.Close();
    }, CancellationToken.None);

    private static bool Labelled(Button button, string label) =>
        button.Content as string == label || button.GetLogicalDescendants().OfType<TextBlock>().Any(text => text.Text == label);
}
