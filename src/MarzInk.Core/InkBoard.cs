namespace MarzInk.Core;

/// <summary>What one Undo takes back: a stroke, a balloon to take off the screen, or a removed balloon to put back.</summary>
public readonly record struct InkUndone<TStroke, TBalloon>(TStroke? Stroke, TBalloon? Balloon, bool Restored)
    where TStroke : class where TBalloon : class;

/// <summary>
/// Draw on screen's balloons and frames (both "balloons" here), in the order they were made (which numbers them in one
/// sequence), and the one undo history they share with the strokes. Moving or resizing one, or changing its words, is
/// not a step of its own.
/// </summary>
public sealed class InkBoard<TStroke, TBalloon> where TStroke : class where TBalloon : class
{
    private readonly record struct Step(TStroke? Stroke, TBalloon? Balloon, int RemovedAt);

    private readonly List<TBalloon> balloons = new();
    private readonly List<Step> steps = new();

    public IReadOnlyList<TBalloon> Balloons => balloons;

    /// <summary>1, 2, 3... in the order made; the numbers close up when one goes. 0 for one that isn't here.</summary>
    public int NumberOf(TBalloon balloon) => balloons.IndexOf(balloon) + 1;

    public void Drew(TStroke stroke) => steps.Add(new Step(stroke, null, -1));

    public void Add(TBalloon balloon)
    {
        balloons.Add(balloon);
        steps.Add(new Step(null, balloon, -1));
    }

    /// <summary>Removed with its cross: Undo brings it back.</summary>
    public void Remove(TBalloon balloon)
    {
        int at = balloons.IndexOf(balloon);
        if (at < 0) return;
        balloons.RemoveAt(at);
        steps.Add(new Step(null, balloon, at));
    }

    /// <summary>Gone for good, as if never made (a balloon left empty).</summary>
    public void Discard(TBalloon balloon)
    {
        balloons.Remove(balloon);
        steps.RemoveAll(s => s.Balloon == balloon);
    }

    /// <summary>Gone for good, as if never drawn (an arrow dragged too short to mean anything).</summary>
    public void Forget(TStroke stroke) => steps.RemoveAll(s => s.Stroke == stroke);

    /// <summary>Takes back the newest step, or null when there is none. Strokes no longer on screen are skipped.</summary>
    public InkUndone<TStroke, TBalloon>? Undo(Func<TStroke, bool> onScreen)
    {
        while (steps.Count > 0)
        {
            var step = steps[^1];
            steps.RemoveAt(steps.Count - 1);
            if (step.Stroke is { } stroke)
            {
                if (onScreen(stroke)) return new(stroke, null, false);
            }
            else if (step.RemovedAt >= 0)
            {
                balloons.Insert(Math.Min(step.RemovedAt, balloons.Count), step.Balloon!);
                return new(null, step.Balloon, true);
            }
            else
            {
                balloons.Remove(step.Balloon!);
                return new(null, step.Balloon, false);
            }
        }
        return null;
    }

    public void Clear()
    {
        balloons.Clear();
        steps.Clear();
    }
}
