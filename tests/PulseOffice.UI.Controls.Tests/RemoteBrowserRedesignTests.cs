using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Localization;
using PulseOffice.Remote;
using PulseOffice.Remote.UI;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RemoteBrowserRedesignTests
{
    private static readonly RemoteConnection Archive = new() { Name = "Team", Protocol = RemoteProtocol.WebDav, Url = "https://dav.example/", User = "u" };

    [Fact]
    public Task Without_archives_the_modal_shows_a_welcome_with_an_add_button() => Run(saving: false, [], storage: new Storage(), (view, _) =>
    {
        Assert.False(view.Archives.IsVisible);
        Assert.Equal(ListState.Empty, view.Welcome.State);
        Assert.True(view.Welcome.Action.IsVisible);
        Assert.Equal("Add archive", view.Welcome.Action.Content);
        Assert.Equal("Open", view.PrimaryButton.Content);
        Assert.False(view.PrimaryButton.IsEnabled);

        view.Welcome.Action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(view.IsEditing);
        Assert.False(view.Archives.IsVisible);
    });

    [Fact]
    public Task Open_is_enabled_only_on_a_file_and_folders_navigate_by_keyboard_and_breadcrumb() => Run(saving: false, [Archive], new Storage(), (view, _) =>
    {
        var folder = view.Folder;
        Assert.Equal(["Team"], folder.Breadcrumb.Segments);
        Assert.Equal(["Docs", "report.odt"], folder.Visible.Select(entry => entry.Name));
        Assert.False(view.PrimaryButton.IsEnabled);

        folder.Entries.SelectedIndex = 1;
        Assert.True(view.PrimaryButton.IsEnabled);

        folder.Entries.SelectedIndex = 0;
        Assert.False(view.PrimaryButton.IsEnabled);
        Press(folder.Entries, Key.Enter);
        Assert.Equal(["Team", "Docs"], folder.Breadcrumb.Segments);
        Assert.Equal(["inner.odt"], folder.Visible.Select(entry => entry.Name));

        Press(folder.Entries, Key.Back);
        Assert.Equal("/", folder.Path);

        Press(folder.Entries, Key.Enter);
        folder.Breadcrumb.Choose(0);
        Assert.Equal(["Team"], folder.Breadcrumb.Segments);

        folder.Filter.Text = "REP";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["report.odt"], folder.Visible.Select(entry => entry.Name));
        folder.Filter.Text = "zzz";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ListState.Empty, folder.State.State);
    });

    [Fact]
    public Task A_failed_listing_shows_an_error_with_retry() => Run(saving: false, [Archive], new Storage { Failures = 1 }, (view, _) =>
    {
        Assert.Equal(ListState.Error, view.Folder.State.State);
        Assert.Contains("unreachable", view.Folder.State.Message, StringComparison.Ordinal);

        view.Folder.State.Action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ListState.Hidden, view.Folder.State.State);
        Assert.Equal(2, view.Folder.Visible.Count);
    });

    [Fact]
    public Task Deleting_an_archive_can_be_undone_and_save_mode_says_save() => Run(saving: true, [Archive], new Storage(), (view, directory) =>
    {
        Assert.Equal("Save", view.PrimaryButton.Content);
        Assert.True(view.PrimaryButton.IsEnabled);

        Press(view.Archives.List, Key.Delete);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(directory.All);
        Assert.Equal(ListState.Empty, view.Welcome.State);

        var undo = view.GetLogicalDescendants().OfType<Button>().Single(button => button.IsVisible && Equals(Label(button), "Undo"));
        undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(directory.All);
        Assert.True(view.Archives.IsVisible);
    });

    private static object? Label(Button button) =>
        button.Content is StackPanel panel ? panel.Children.OfType<TextBlock>().FirstOrDefault()?.Text : button.Content;

    [Fact]
    public Task The_modified_column_follows_the_interface_language_not_the_system_region() => Run(saving: false, [Archive], new Storage(), (view, _) =>
    {
        var expected = DateTimeOffset.UnixEpoch.LocalDateTime.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("de-DE"));
        var shown = view.Folder.Entries.GetLogicalDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.Contains(expected, shown);
    }, UiLanguage.German, CultureInfo.GetCultureInfo("it-IT"));

    private static void Press(Control target, Key key) =>
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });

    private static Task Run(bool saving, RemoteConnection[] archives, Storage storage, Action<RemoteBrowserView, Directory> check, UiLanguage? language = null, CultureInfo? system = null) =>
        MacroEventsViewTests.Session.Dispatch(() =>
        {
            var previous = CultureInfo.CurrentCulture;
            if (system is not null) CultureInfo.CurrentCulture = system;
            try
            {
                var texts = new TextCatalog(language ?? UiLanguage.English);
                var directory = new Directory(archives);
                var view = new RemoteBrowserView(directory, new Provider(storage), new Credentials(), new RemoteFileNames(),
                    texts, new DiagnosticTexts(texts), saving, new IconCatalog(), saving ? "a.odt" : null);
                var window = new Window { Width = 860, Height = 520, Content = view };
                window.Show();
                Dispatcher.UIThread.RunJobs();
                check(view, directory);
                window.Close();
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }, CancellationToken.None);

    private sealed class Directory(IEnumerable<RemoteConnection> initial) : IRemoteConnectionDirectory
    {
        private readonly List<RemoteConnection> _all = [.. initial];

        public IReadOnlyList<RemoteConnection> All => _all.ToList();

        public RemoteConnection? Find(string name) => _all.FirstOrDefault(known => known.Name == name);

        public void Save(RemoteConnection connection)
        {
            Remove(connection.Name);
            _all.Add(connection);
        }

        public bool Remove(string name) => _all.RemoveAll(known => known.Name == name) > 0;
    }

    private sealed class Credentials : IRemoteCredentials
    {
        public Task<string?> PasswordAsync(RemoteConnection connection, CancellationToken ct = default) => Task.FromResult<string?>(null);

        public Task<bool> KeepPasswordAsync(RemoteConnection connection, string password, CancellationToken ct = default) => Task.FromResult(true);

        public Task ForgetAsync(RemoteConnection connection, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class Provider(Storage storage) : IRemoteStorageProvider
    {
        public IRemoteStorage For(RemoteProtocol protocol) => storage;
    }

    private sealed class Storage : IRemoteStorage
    {
        public int Failures { get; set; }

        public RemoteProtocol Protocol => RemoteProtocol.WebDav;

        public Task<OperationResult<IReadOnlyList<RemoteEntry>>> ListAsync(RemoteConnection connection, string path, CancellationToken ct = default)
        {
            if (Failures-- > 0)
                return Task.FromResult(OperationResult<IReadOnlyList<RemoteEntry>>.Fail(Diagnostic.Error("TEST999", "Server unreachable")));

            IReadOnlyList<RemoteEntry> entries = path == "/"
                ? [new("report.odt", "/report.odt", false, 2048, DateTimeOffset.UnixEpoch), new("Docs", "/Docs", true, 0, null)]
                : [new("inner.odt", "/Docs/inner.odt", false, 10, null)];
            return Task.FromResult(OperationResult<IReadOnlyList<RemoteEntry>>.Ok(entries));
        }

        public Task<OperationResult<RemoteContent>> ReadAsync(RemoteConnection connection, string path, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<OperationResult<RemoteWriteOutcome>> WriteAsync(RemoteConnection connection, string path, byte[] content, RemoteWriteConditions? conditions, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<OperationResult<RemoteLock>> LockAsync(RemoteConnection connection, string path, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<OperationResult<bool>> UnlockAsync(RemoteConnection connection, RemoteLock held, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
