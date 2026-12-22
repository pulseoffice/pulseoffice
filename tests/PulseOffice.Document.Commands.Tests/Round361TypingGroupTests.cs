using Xunit;

namespace PulseOffice.Document.Commands.Tests;

public sealed class Round361TypingGroupTests
{
    private sealed class AlwaysContinues : IUndoMergeKey
    {
        public bool Continues(IUndoMergeKey previous) => true;

        public IUndoMergeKey Join(IUndoMergeKey previous) => this;
    }

    private sealed class ManualTime : TimeProvider
    {
        public long Ticks { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Ticks;
    }

    private static MergeableAction Typed() => new("typing", [new DelegateAction("t", () => { }, () => { })], new AlwaysContinues());

    [Fact]
    public void Typing_merges_until_merging_is_ended_or_a_pause_passes()
    {
        var time = new ManualTime();
        var stack = new UndoStack(time: time);

        stack.Push(Typed());
        stack.Push(Typed());
        Assert.Single(stack.DoneDescriptions);

        stack.EndMerging();
        stack.Push(Typed());
        Assert.Equal(2, stack.DoneDescriptions.Count);

        time.Ticks += (UndoStack.MergePause + TimeSpan.FromSeconds(1)).Ticks;
        stack.Push(Typed());
        Assert.Equal(3, stack.DoneDescriptions.Count);
    }
}
