namespace TomatoTower.Core;

public enum TimerState { Ready, Running, Paused, Finished }

/// <summary>One work session that counts down from <see cref="Length"/>.
/// The time left is worked out from clock timestamps (not by counting ticks), so it stays exact
/// however often or rarely <see cref="Tick"/> is called.</summary>
public sealed class PomodoroTimer
{
    public static readonly TimeSpan DefaultWorkLength = TimeSpan.FromMinutes(25);

    readonly IClock _clock;
    TimeSpan _remainingAtMark;   // time left when the timer last started or resumed
    DateTime _markUtc;           // when that was

    public PomodoroTimer(IClock clock, TimeSpan length)
    {
        if (length <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(length), "Length must be positive.");
        _clock = clock;
        Length = length;
        _remainingAtMark = length;
    }

    public TimeSpan Length { get; }

    public TimerState State { get; private set; } = TimerState.Ready;

    public bool IsRunning => State == TimerState.Running;

    /// <summary>Raised once, from <see cref="Tick"/> or <see cref="Pause"/>, when the countdown reaches zero.</summary>
    public event EventHandler? Finished;

    public TimeSpan Remaining
    {
        get
        {
            if (State != TimerState.Running) return _remainingAtMark;
            var elapsed = _clock.UtcNow - _markUtc;
            if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero; // clock went backwards: don't add time
            var left = _remainingAtMark - elapsed;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>Starts from Ready, resumes from Paused, or begins a fresh session after Finished.
    /// Does nothing if already running.</summary>
    public void Start()
    {
        if (State == TimerState.Running) return;
        if (State == TimerState.Finished) _remainingAtMark = Length;
        _markUtc = _clock.UtcNow;
        State = TimerState.Running;
    }

    /// <summary>Freezes the countdown. Does nothing unless running. If the time is already up,
    /// the session finishes instead of pausing.</summary>
    public void Pause()
    {
        if (State != TimerState.Running) return;
        var left = Remaining;
        if (left <= TimeSpan.Zero) { Finish(); return; }
        _remainingAtMark = left;
        State = TimerState.Paused;
    }

    public void Toggle()
    {
        if (IsRunning) Pause(); else Start();
    }

    /// <summary>Call regularly while running; moves to Finished when the time is up.</summary>
    public void Tick()
    {
        if (State == TimerState.Running && Remaining <= TimeSpan.Zero) Finish();
    }

    void Finish()
    {
        _remainingAtMark = TimeSpan.Zero;
        State = TimerState.Finished;
        Finished?.Invoke(this, EventArgs.Empty);
    }
}
