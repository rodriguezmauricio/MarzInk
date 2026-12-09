namespace MarzInk.Core;

/// <summary>
/// What one Undo takes back, or one Redo brings again: a stroke (Undo: take it off the screen; Redo: put it back), or a
/// balloon to put on the screen (<c>Restored</c>) or to take off it.
/// <c>Erased</c>: strokes the eraser took in one sweep, to put back on the screen (<c>Restored</c>) or take off again.
/// </summary>
public readonly record struct InkUndone<TStroke, TBalloon>(TStroke? Stroke, TBalloon? Balloon, bool Restored, IReadOnlyList<TStroke>? Erased = null)
    where TStroke : class where TBalloon : class;

/// <summary>
/// Draw on screen's balloons and frames (both "balloons" here), in the order they were made (which numbers them in one
/// sequence), and the one undo history they share with the strokes. Moving or resizing one, or changing its words, is
/// not a step of its own. What Undo takes back waits for Redo until something new is drawn, made or removed.
/// </summary>
public sealed class InkBoard<TStroke, TBalloon> where TStroke : class where TBalloon : class
{
    private readonly record struct Step(TStroke? Stroke, TBalloon? Balloon, int RemovedAt, IReadOnlyList<TStroke>? Erased = null);

    private readonly List<TBalloon> balloons = new();
    private readonly List<Step> steps = new();

    /// <summary>Steps Undo took back, newest last. <c>RemovedAt</c> is where the balloon stood when it came off.</summary>
    private readonly List<Step> undone = new();

    public bool CanRedo => undone.Count > 0;

    public IReadOnlyList<TBalloon> Balloons => balloons;

    /// <summary>1, 2, 3... in the order made; the numbers close up when one goes. 0 for one that isn't here.</summary>
    public int NumberOf(TBalloon balloon) => balloons.IndexOf(balloon) + 1;

    public void Drew(TStroke stroke)
    {
        undone.Clear();
        steps.Add(new Step(stroke, null, -1));
    }

    public void Add(TBalloon balloon)
    {
        undone.Clear();
        balloons.Add(balloon);
        steps.Add(new Step(null, balloon, -1));
    }

    /// <summary>Removed with its cross: Undo brings it back.</summary>
    public void Remove(TBalloon balloon)
    {
        int at = balloons.IndexOf(balloon);
        if (at < 0) return;
        undone.Clear();
        balloons.RemoveAt(at);
        steps.Add(new Step(null, balloon, at));
    }

    /// <summary>Strokes the eraser took in one sweep (one press to release): one Undo puts all of them back.</summary>
    public void Erased(IReadOnlyList<TStroke> strokes)
    {
        if (strokes.Count == 0) return;
        undone.Clear();
        steps.Add(new Step(null, null, -1, strokes.ToArray()));
    }

    /// <summary>The strokes drawn (and not undone) that are still here, oldest first: what the eraser can take.</summary>
    public IEnumerable<TStroke> Strokes => steps.Where(s => s.Stroke != null).Select(s => s.Stroke!);

    /// <summary>Gone for good, as if never made (a balloon left empty).</summary>
    public void Discard(TBalloon balloon)
    {
        balloons.Remove(balloon);
        steps.RemoveAll(s => s.Balloon == balloon);
        undone.RemoveAll(s => s.Balloon == balloon);
    }

    /// <summary>Gone for good, as if never drawn (an arrow dragged too short to mean anything).</summary>
    public void Forget(TStroke stroke)
    {
        steps.RemoveAll(s => s.Stroke == stroke);
        undone.RemoveAll(s => s.Stroke == stroke);
        Unerase(steps, stroke);
        Unerase(undone, stroke);
    }

    /// <summary>Takes back the newest step, or null when there is none. Strokes no longer on screen are skipped.</summary>
    public InkUndone<TStroke, TBalloon>? Undo(Func<TStroke, bool> onScreen)
    {
        while (steps.Count > 0)
        {
            var step = steps[^1];
            steps.RemoveAt(steps.Count - 1);
            if (step.Erased is { } erased)
            {
                undone.Add(step);
                return new(null, null, true, erased); // the sweep: its strokes come back
            }
            if (step.Stroke is { } stroke)
            {
                if (!onScreen(stroke)) continue;
                undone.Add(step);
                return new(stroke, null, false);
            }
            if (step.RemovedAt >= 0)
            {
                balloons.Insert(Math.Min(step.RemovedAt, balloons.Count), step.Balloon!);
                undone.Add(step); // a removal: Redo removes it again
                return new(null, step.Balloon, true);
            }
            int at = balloons.IndexOf(step.Balloon!);
            if (at >= 0) balloons.RemoveAt(at);
            undone.Add(new Step(null, step.Balloon, -2 - Math.Max(at, 0))); // a making: Redo puts it back where it stood
            return new(null, step.Balloon, false);
        }
        return null;
    }

    /// <summary>Brings back the newest step Undo took back, or null when there is none.</summary>
    public InkUndone<TStroke, TBalloon>? Redo()
    {
        if (undone.Count == 0) return null;
        var step = undone[^1];
        undone.RemoveAt(undone.Count - 1);
        if (step.Erased is { } erased)
        {
            steps.Add(step);
            return new(null, null, false, erased); // the sweep again: its strokes go
        }
        if (step.Stroke is { } stroke)
        {
            steps.Add(step);
            return new(stroke, null, false);
        }
        var balloon = step.Balloon!;
        if (step.RemovedAt >= 0)
        {
            int at = balloons.IndexOf(balloon);
            if (at >= 0) balloons.RemoveAt(at);
            steps.Add(new Step(null, balloon, Math.Max(at, 0)));
            return new(null, balloon, false);
        }
        balloons.Insert(Math.Min(-2 - step.RemovedAt, balloons.Count), balloon);
        steps.Add(new Step(null, balloon, -1));
        return new(null, balloon, true);
    }

    /// <summary>Drops <paramref name="stroke"/> from every sweep in <paramref name="list"/>, and sweeps left empty.</summary>
    private static void Unerase(List<Step> list, TStroke stroke)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i].Erased is not { } erased || !erased.Contains(stroke)) continue;
            var left = erased.Where(s => s != stroke).ToArray();
            if (left.Length == 0) list.RemoveAt(i);
            else list[i] = list[i] with { Erased = left };
        }
    }

    public void Clear()
    {
        balloons.Clear();
        steps.Clear();
        undone.Clear();
    }
}
