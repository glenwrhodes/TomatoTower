namespace TomatoTower.Core;

public enum Phase { Work, ShortBreak, LongBreak }

public enum TimerState { Ready, Running, Paused }

/// <summary>Phase lengths. Every <see cref="LongBreakEvery"/>-th break is a long break.</summary>
public sealed record TimerSettings(TimeSpan Work, TimeSpan ShortBreak, TimeSpan LongBreak, int LongBreakEvery)
{
    public static TimerSettings Default { get; } =
        new(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), 4);

    public TimeSpan LengthOf(Phase phase) => phase switch
    {
        Phase.Work => Work,
        Phase.ShortBreak => ShortBreak,
        _ => LongBreak,
    };

    public void Validate()
    {
        if (Work <= TimeSpan.Zero || ShortBreak <= TimeSpan.Zero || LongBreak <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(TimerSettings), "Phase lengths must be positive.");
        if (LongBreakEvery < 1)
            throw new ArgumentOutOfRangeException(nameof(LongBreakEvery), "LongBreakEvery must be at least 1.");
    }
}

public sealed class PhaseCompletedEventArgs(Phase phase, DateTime startedUtc, DateTime endedUtc, bool skipped) : EventArgs
{
    public Phase Phase { get; } = phase;
    /// <summary>When the phase first started running (pauses included in the span to EndedUtc).</summary>
    public DateTime StartedUtc { get; } = startedUtc;
    public DateTime EndedUtc { get; } = endedUtc;
    /// <summary>True if the phase was ended early with Skip rather than running out.</summary>
    public bool Skipped { get; } = skipped;
}

/// <summary>Work / break cycle: Work, Break, Work, Break, ... with every 4th break a long one.
/// When a phase runs out the next one starts straight away, timed from the exact moment the
/// previous one ended. Time left is worked out from clock timestamps (not by counting ticks),
/// so it stays exact however often or rarely <see cref="Tick"/> is called.</summary>
public sealed class PomodoroTimer
{
    readonly IClock _clock;
    TimeSpan _remainingAtMark;   // time left in this phase when it last started or resumed
    DateTime _markUtc;           // when that was
    DateTime? _phaseStartedUtc;  // when this phase first started running (null until it has)
    int _breaksStarted;

    public PomodoroTimer(IClock clock, TimerSettings? settings = null)
    {
        Settings = settings ?? TimerSettings.Default;
        Settings.Validate();
        _clock = clock;
        _remainingAtMark = Settings.Work;
    }

    public TimerSettings Settings { get; }

    public Phase Phase { get; private set; } = Phase.Work;

    public TimerState State { get; private set; } = TimerState.Ready;

    public bool IsRunning => State == TimerState.Running;

    public TimeSpan PhaseLength => Settings.LengthOf(Phase);

    /// <summary>Raised after the timer has moved on to the next phase (so <see cref="Phase"/> is
    /// already the new one); the event args describe the phase that just ended.</summary>
    public event EventHandler<PhaseCompletedEventArgs>? PhaseCompleted;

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

    /// <summary>Starts from Ready or resumes from Paused. Does nothing if already running.</summary>
    public void Start()
    {
        if (State == TimerState.Running) return;
        _markUtc = _clock.UtcNow;
        if (State == TimerState.Ready) _phaseStartedUtc = _markUtc;
        State = TimerState.Running;
    }

    /// <summary>Freezes the countdown. Does nothing unless running.</summary>
    public void Pause()
    {
        Tick();
        if (State != TimerState.Running) return;
        _remainingAtMark = Remaining;
        State = TimerState.Paused;
    }

    public void Toggle()
    {
        if (IsRunning) Pause(); else Start();
    }

    /// <summary>Ends the current phase now and moves to the next. If the timer was running the
    /// next phase starts running; otherwise it waits, full length, for Start.</summary>
    public void Skip()
    {
        Tick();
        var now = _clock.UtcNow;
        var ended = Phase;
        var started = _phaseStartedUtc ?? now;
        bool wasRunning = IsRunning;
        MoveToNextPhase();
        _markUtc = now;
        _phaseStartedUtc = wasRunning ? now : null;
        if (!wasRunning) State = TimerState.Ready;
        PhaseCompleted?.Invoke(this, new PhaseCompletedEventArgs(ended, started, now, skipped: true));
    }

    /// <summary>Call regularly while running. Moves through every phase that has run out
    /// (more than one if the tick is very late), each starting when the last one ended.</summary>
    public void Tick()
    {
        while (State == TimerState.Running)
        {
            var phaseEnd = _markUtc + _remainingAtMark;
            if (_clock.UtcNow < phaseEnd) return;
            var ended = Phase;
            var started = _phaseStartedUtc ?? _markUtc;
            MoveToNextPhase();
            _markUtc = phaseEnd;
            _phaseStartedUtc = phaseEnd;
            PhaseCompleted?.Invoke(this, new PhaseCompletedEventArgs(ended, started, phaseEnd, skipped: false));
        }
    }

    void MoveToNextPhase()
    {
        if (Phase == Phase.Work)
        {
            _breaksStarted++;
            Phase = _breaksStarted % Settings.LongBreakEvery == 0 ? Phase.LongBreak : Phase.ShortBreak;
        }
        else
        {
            Phase = Phase.Work;
        }
        _remainingAtMark = PhaseLength;
    }
}
