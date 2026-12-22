using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ViewportDeferredHostTests
{
    [Fact]
    public Task Only_hosts_near_the_viewport_realize_and_scrolling_realizes_the_rest() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var built = 0;
        var hosts = Enumerable.Range(0, 60).Select(_ => new ViewportDeferredHost(() =>
        {
            built++;
            return new Border { Height = 100 };
        }, 0.5)).ToList();
        var stack = new StackPanel();
        foreach (var host in hosts) stack.Children.Add(host);
        var scroll = new ScrollViewer { Content = stack };
        var window = new Window { Width = 200, Height = 300, Content = scroll };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(hosts[0].IsRealized);
        Assert.InRange(hosts[59].Bounds.Height, 50, 100);
        Assert.InRange(hosts.Count(host => host.IsRealized), 1, 10);
        Assert.False(hosts[59].IsRealized);
        Assert.Equal(hosts.Count(host => host.IsRealized), built);

        scroll.Offset = new Avalonia.Vector(0, stack.Bounds.Height);
        Dispatcher.UIThread.RunJobs();

        Assert.True(hosts[59].IsRealized);
        window.Close();
    }, CancellationToken.None);
}

public sealed class Round352ViewportReleaseTests
{
    [Fact]
    public Task Hosts_far_from_the_viewport_release_their_content_and_keep_their_height() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var hosts = Enumerable.Range(0, 40).Select(_ => new ViewportDeferredHost(() => new Border { Height = 100 }, 0.5)).ToList();
        var stack = new StackPanel();
        foreach (var host in hosts) stack.Children.Add(host);
        var scroll = new ScrollViewer { Content = stack };
        var window = new Window { Width = 200, Height = 300, Content = scroll };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(hosts[0].IsRealized);

        scroll.Offset = new Avalonia.Vector(0, stack.Bounds.Height);
        Dispatcher.UIThread.RunJobs();

        Assert.True(hosts[39].IsRealized);
        Assert.False(hosts[0].IsRealized);
        Assert.Equal(100, hosts[0].Bounds.Height, 1);
        window.Close();
    }, CancellationToken.None);
}
