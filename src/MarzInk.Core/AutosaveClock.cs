namespace MarzInk.Core;

/// <summary>Save after a short pause, or periodically while one edit is still in progress.</summary>
public sealed class AutosaveClock
{
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan MaximumWait = TimeSpan.FromSeconds(10);
    private DateTime? first, last;

    public bool IsDirty => first.HasValue;

    public void Changed(DateTime now)
    {
        first = first is not { } earliest || now < earliest ? now : earliest;
        last = last is not { } latest || now > latest ? now : latest;
    }

    public bool Due(DateTime now) =>
        first is { } earliest && last is { } latest && (now - latest >= Quiet || now - earliest >= MaximumWait);

    public void Saved(DateTime now)
    {
        if (last > now) first = last;
        else first = last = null;
    }
}
