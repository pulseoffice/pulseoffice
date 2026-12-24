using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class X4bShellTests
{
    [Fact]
    public void Status_segments_keep_the_values_written_for_each_window()
    {
        IStatusBarService status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), new NotificationHistory(TimeProvider.System));
        var segment = status.Register("folio.page", StatusSegmentKind.Contextual, ModuleKind.Documents);
        object first = new(), second = new();
        using (status.WritingFor(first))
        {
            status.ActiveModule = ModuleKind.Documents;
            segment.Text = "Page 1 of 3";
        }
        using (status.WritingFor(second))
        {
            status.ActiveModule = ModuleKind.Sheets;
            segment.Text = "Page 9 of 9";
        }

        Assert.Equal("Page 1 of 3", status.StateIn(first, segment).Text);
        Assert.Equal("Page 9 of 9", status.StateIn(second, segment).Text);
        Assert.True(status.IsShownIn(first, segment));
        Assert.False(status.IsShownIn(second, segment));
        Assert.Equal("Page 9 of 9", status.StateIn(new object(), segment).Text);
    }

    [Fact]
    public void Gtk_edge_constraints_name_the_tiled_sides()
    {
        var decode = new GtkEdgeConstraints();
        Assert.Equal(TiledEdges.None, decode.Decode(0b1010_1010));
        Assert.Equal(TiledEdges.Left | TiledEdges.Top | TiledEdges.Bottom, decode.Decode(0b0101_0001));
    }

    [Fact]
    public void Portal_request_naming_follows_the_portal_rules_and_reads_the_read_only_tick()
    {
        var naming = new PortalRequestNaming();
        Assert.Equal("/org/freedesktop/portal/desktop/request/1_42/tok", naming.RequestPath(":1.42", "tok"));
        Assert.Equal(["[!~]*.odt", "~[!$]*.odt", "[!~]*.docx", "~[!$]*.docx"], naming.Patterns(new FileFilter("Text", ["odt", ".docx"])));
        var answer = naming.Answer(0, ["file:///tmp/a%20b.odt"], writable: false);
        Assert.Equal("/tmp/a b.odt", Assert.Single(answer!.Paths));
        Assert.True(answer.ReadOnly);
        Assert.False(naming.Answer(0, ["file:///tmp/a.odt"], writable: null)!.ReadOnly);
        Assert.Null(naming.Answer(1, ["file:///tmp/a.odt"], writable: true));
    }

    [Fact]
    public void A_host_bound_document_keeps_its_title_until_saved_elsewhere()
    {
        var host = new OpenDocument(ModuleKind.Documents, "host", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        var embedded = new OpenDocument(ModuleKind.Sheets, "tmp", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        embedded.MarkSaved("/tmp/object-1/Data.ods", "Data.ods");
        embedded.BindToHost(host, "Data (object in host)");

        embedded.MarkSaved("/tmp/object-1/Data.ods", "Data.ods");
        Assert.True(embedded.IsHostBound);
        Assert.Equal("Data (object in host)", embedded.Title);
        Assert.Same(host, embedded.ReturnsTo);

        embedded.MarkSaved("/home/user/Data.ods", "Data.ods");
        Assert.False(embedded.IsHostBound);
        Assert.Equal("Data", embedded.Title);
    }
}
