using System.Collections.Concurrent;

using Microsoft.Extensions.Time.Testing;

namespace PromptCards.Messaging.UnitTests;

internal sealed class RecordingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
{
    private readonly ConcurrentStack<TimeSpan> _waits = new();

    public TimeSpan? LastWait => _waits.TryPeek(out var wait) ? wait : null;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        _waits.Push(dueTime);

        return timer;
    }
}
