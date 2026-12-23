using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class RangeLinkRefresherTests : IDisposable
{
    private static readonly SheetRangeLink Periodic = new("/books/a.ods", "Q1", "A1:B2") { Refresh = RangeLinkRefresh.Every(5) };

    private readonly Clock _clock = new();
    private readonly Host _host = new();
    private readonly Reader _reader = new();
    private readonly Dialogs _dialogs = new();
    private readonly SlideShowActivity _shows = new();
    private readonly DocumentWorkspace _workspace = new();
    private readonly NotificationHistory _notices;
    private readonly RangeLinkRefresher _refresher;
    private readonly OpenDocument _document = new(ModuleKind.Documents, "Doc", new Border(), new UndoStack()) { Model = new object() };
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("range-consent").FullName;

    public RangeLinkRefresherTests()
    {
        _notices = new NotificationHistory(_clock);
        _refresher = Create(new StatusBarService(_clock, new NotificationCenter(_clock), _notices));
        _host.Ranges = [new LinkedRange("t", Periodic, RangeLinkForm.Table)];
        _document.RestoreLocation("/documents/report.odt");
        _workspace.Open(_document);
    }

    private RangeLinkRefresher Create(IStatusBarService status) => new(_workspace, [_host], _reader, Consents(), _dialogs, _shows, status,
        new TextCatalog(UiLanguage.English), _clock, NullLogger<RangeLinkRefresher>.Instance);

    private FileRangeLinkConsents Consents() => new(Path.Combine(_folder, "consents.json"), NullLogger<FileRangeLinkConsents>.Instance);

    private Task Tick() => _refresher.TickAsync(CancellationToken.None);

    [Fact]
    public async Task A_document_from_someone_else_refreshes_only_after_the_user_agreed_and_the_consent_is_remembered()
    {
        _refresher.Greet(_document);
        await Tick();
        Assert.Equal(0, _reader.Reads);
        Assert.True(Assert.Single(_notices.Entries).Notification is { IsProminent: true, Action: CommandNotificationAction { CommandId: "update" } });

        _refresher.Approve(_document, [Periodic]);
        await Tick();

        Assert.Equal(1, _host.Applied);
        Assert.True(Consents().Holds("/documents/report.odt", Periodic));
        Assert.False(Consents().Holds("/documents/other.odt", Periodic));
        Assert.False(Consents().Holds("/documents/report.odt", Periodic with { Range = "A1:Z99" }));
    }

    [Fact]
    public async Task The_source_is_read_when_the_interval_is_over_and_the_file_changed()
    {
        _refresher.Approve(_document, [Periodic]);
        await Tick();
        await Tick();
        Assert.Equal(1, _reader.Reads);

        _clock.Now += TimeSpan.FromMinutes(6);
        await Tick();
        Assert.Equal(1, _reader.Reads);

        _clock.Now += TimeSpan.FromMinutes(6);
        _reader.Version = "2";
        await Tick();
        Assert.Equal(2, _reader.Reads);
        Assert.Equal(2, _host.Applied);

        _clock.Now += TimeSpan.FromMinutes(6);
        _reader.Version = "2b";
        _reader.Digest = "2";
        await Tick();
        Assert.Equal(3, _reader.Reads);
        Assert.Equal(2, _host.Applied);
    }

    [Fact]
    public async Task Nothing_refreshes_under_a_dialog_in_a_show_while_typing_in_a_read_only_document_or_over_steps_to_redo()
    {
        _refresher.Approve(_document, [Periodic]);
        _dialogs.IsDialogOpen = true;
        await Tick();
        _dialogs.IsDialogOpen = false;
        using (_shows.Begin()) await Tick();
        _host.Typing = true;
        await Tick();
        _host.Typing = false;
        _document.IsReadOnly = true;
        await Tick();
        _document.IsReadOnly = false;
        _document.History.Push(new DelegateAction("step", () => { }, () => { }));
        _document.History.Undo();
        await Tick();
        Assert.Equal(0, _reader.Reads);
        _document.History.DiscardRedo();

        _reader.OnRead = () => _dialogs.IsDialogOpen = true;
        await Tick();
        Assert.Equal(1, _reader.Reads);
        Assert.Equal(0, _host.Applied);

        (_reader.OnRead, _dialogs.IsDialogOpen) = (null, false);
        await Tick();
        Assert.Equal(1, _host.Applied);
    }

    [Fact]
    public async Task A_failing_link_is_reported_once_and_again_only_after_it_worked()
    {
        _refresher.Approve(_document, [Periodic]);
        _reader.Version = null;
        for (var tick = 0; tick < 3; tick++)
        {
            await Tick();
            _clock.Now += TimeSpan.FromMinutes(6);
        }
        Assert.Equal(1, _notices.Entries.Sum(entry => entry.Repeats));

        _reader.Version = "3";
        await Tick();
        _clock.Now += TimeSpan.FromMinutes(6);
        _reader.Version = null;
        await Tick();
        Assert.Equal(2, _notices.Entries.Sum(entry => entry.Repeats));
    }

    public void Dispose() => Directory.Delete(_folder, true);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Host : IRangeLinkHost
    {
        public IReadOnlyList<LinkedRange> Ranges { get; set; } = [];

        public bool Typing { get; set; }

        public int Applied { get; private set; }

        public ModuleKind Module => ModuleKind.Documents;

        public string UpdateCommand => "update";

        public IReadOnlyList<LinkedRange> Links(object model) => Ranges;

        public bool CanRefresh(OpenDocument document, LinkedRange range) => !Typing;

        public void Apply(OpenDocument document, IReadOnlyList<RangeLinkReading> readings)
        {
            Applied++;
            Ranges = [.. Ranges.Select(range => readings.FirstOrDefault(reading => reading.Range.Id == range.Id) is { } reading ? range with { Link = reading.Link } : range)];
        }
    }

    private sealed class Reader : ISheetRangeLinkReader
    {
        public string? Version { get; set; } = "1";

        public string? Digest { get; set; }

        public int Reads { get; private set; }

        public Action? OnRead { get; set; }

        public IReadOnlyList<string> Extensions => [".ods"];

        public string? Stamp(string source) => Version;

        public Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> ranges, CancellationToken ct)
        {
            Reads++;
            OnRead?.Invoke();
            return Task.FromResult<IReadOnlyList<RangeLinkReading>>(Version is null ? [] : [.. ranges.Select(range => new RangeLinkReading(range, Digest ?? Version))]);
        }
    }

    private sealed class Dialogs : IDialogService
    {
        public bool IsDialogOpen { get; set; }

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) => throw new NotSupportedException();

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => throw new NotSupportedException();

        public void Close(object? result) => throw new NotSupportedException();
    }
}
