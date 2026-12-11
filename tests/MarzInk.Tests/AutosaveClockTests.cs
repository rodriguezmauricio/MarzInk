using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class AutosaveClockTests
{
    private static readonly DateTime Start = new(2026, 12, 11, 12, 0, 0);

    [Fact]
    public void An_unchanged_or_saved_drawing_is_not_due()
    {
        var clock = new AutosaveClock();
        Assert.False(clock.Due(Start.AddHours(1)));
        clock.Changed(Start);
        clock.Saved(Start.AddSeconds(1));
        Assert.False(clock.Due(Start.AddHours(1)));
        Assert.False(clock.IsDirty);
    }

    [Fact]
    public void A_pause_of_one_and_a_half_seconds_marks_it_due()
    {
        var clock = new AutosaveClock();
        clock.Changed(Start);
        clock.Changed(Start.AddSeconds(1));
        Assert.False(clock.Due(Start.AddMilliseconds(2499)));
        Assert.True(clock.Due(Start.AddMilliseconds(2500)));
    }

    [Fact]
    public void Continuous_changes_cannot_postpone_saving_more_than_ten_seconds()
    {
        var clock = new AutosaveClock();
        for (int i = 0; i < 10; i++) clock.Changed(Start.AddSeconds(i));
        clock.Changed(Start.AddMilliseconds(9999));
        Assert.False(clock.Due(Start.AddMilliseconds(9999)));
        Assert.True(clock.Due(Start.AddSeconds(10)));
    }

    [Fact]
    public void Completing_an_older_snapshot_does_not_clear_more_recent_work()
    {
        var clock = new AutosaveClock();
        clock.Changed(Start);
        clock.Changed(Start.AddSeconds(1));
        clock.Saved(Start);
        Assert.True(clock.IsDirty);
        Assert.True(clock.Due(Start.AddSeconds(2.5)));
    }
}
