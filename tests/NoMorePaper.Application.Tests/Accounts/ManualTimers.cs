namespace NoMorePaper.Application.Tests.Accounts;

/// <summary>Timers that run out only when the test says so, e.g. the time budget of a cancellation.</summary>
internal sealed class ManualTimers : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state);
        _timers.Add(timer);
        return timer;
    }

    /// <summary>Lets every timer created so far run out, unless it was stopped.</summary>
    public void Expire()
    {
        foreach (var timer in _timers.ToList())
        {
            timer.Expire();
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
    {
        private bool _stopped;

        public void Expire()
        {
            if (!_stopped)
            {
                _stopped = true;
                callback(state);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _stopped = dueTime == Timeout.InfiniteTimeSpan;
            return true;
        }

        public void Dispose() => _stopped = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
