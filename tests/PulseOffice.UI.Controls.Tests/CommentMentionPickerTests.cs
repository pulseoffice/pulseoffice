using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class CommentMentionPickerTests
{
    private sealed class RecordingPopup : IChoiceListPopup
    {
        public bool IsOpen { get; private set; }

        public bool HasFocusWithin { get; set; }

        public Action<string>? Chosen { get; private set; }

        public void Show(Control host, Rect anchor, IReadOnlyList<string> choices, string? current, Action<string> chosen, Action? closed = null)
        {
            IsOpen = true;
            Chosen = chosen;
        }

        public void Close() => IsOpen = false;

        public bool HandleKey(Key key) => false;
    }

    private sealed class Pickers(RecordingPopup popup) : IMentionPickers
    {
        public MentionPicker Create() => new(new MentionQuery(), popup);
    }

    private sealed class People : IReviewSource
    {
        public ReviewAbilities Abilities => ReviewAbilities.None;
        public IReadOnlyList<ReviewItem> Changes => [];
        public IReadOnlyList<ReviewItem> Comments => [];
        public string? Current => null;
        IReadOnlyList<string> IReviewSource.People => ["Ada Lovelace"];
        public void Go(string id) { }
        public void Accept(IReadOnlyList<string> ids) { }
        public void Reject(IReadOnlyList<string> ids) { }
        public void Reply(string id, string text) { }
        public void Edit(string id, string text) { }
        public void ToggleResolved(IReadOnlyList<string> ids) { }
        public void Delete(IReadOnlyList<string> ids) { }
        public event EventHandler? Changed { add { } remove { } }
    }

    [Fact]
    public Task A_balloon_without_its_own_people_offers_the_active_module_reviewers() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        var popup = new RecordingPopup();
        var balloon = new CommentBalloon(new TextCatalog(UiLanguage.English), new Pickers(popup), reviews: new People());

        balloon.Show(new CommentBalloonRequest(new CommentPlace(host, new Rect(10, 10, 20, 20)), CommentBalloonKind.New), _ => { });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        balloon.Editor!.Text = "@Ad";
        balloon.Editor.CaretIndex = 3;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(popup.IsOpen);
        balloon.Cancel();
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Clicking_into_the_picker_keeps_it_open_so_the_click_inserts_the_name() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new TextBox();
        var window = new Window { Content = box };
        window.Show();
        var popup = new RecordingPopup();
        new MentionPicker(new MentionQuery(), popup).Attach(box, () => ["Ada Lovelace"]);
        box.Focus();
        box.Text = "Hi @Ad";
        box.CaretIndex = 6;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(popup.IsOpen);

        popup.HasFocusWithin = true;
        var other = new Button();
        window.Content = new StackPanel { Children = { new Border(), other } };
        Assert.True(popup.IsOpen);
        popup.Chosen!("Ada Lovelace");

        Assert.StartsWith("Hi @Ada Lovelace", box.Text);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
