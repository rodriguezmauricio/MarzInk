using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ShapeTests
{
    private static BalloonPoint P(double x, double y) => new(x, y);

    [Fact]
    public void Shift_makes_the_circle_box_square_toward_the_pointer()
    {
        Assert.Equal(P(140, 90), Shapes.Corner(P(100, 100), P(140, 90), round: false));
        Assert.Equal(P(140, 60), Shapes.Corner(P(100, 100), P(140, 90), round: true));
        Assert.Equal(P(70, 130), Shapes.Corner(P(100, 100), P(80, 130), round: true));
        var (x, y, w, h) = Shapes.Box(P(140, 60), P(100, 100));
        Assert.Equal((100.0, 60.0, 40.0, 40.0), (x, y, w, h));
    }

    [Fact]
    public void A_tiny_drag_makes_no_shape()
    {
        Assert.False(Shapes.IsBigEnough(P(10, 10), P(13, 14)));
        Assert.True(Shapes.IsBigEnough(P(10, 10), P(10, 17)));
    }

    [Fact]
    public void Steps_count_on_from_the_highest_on_screen()
    {
        Assert.Equal(1, Shapes.NextStep(Array.Empty<int>()));
        Assert.Equal(3, Shapes.NextStep(new[] { 1, 2 }));
        Assert.Equal(4, Shapes.NextStep(new[] { 3, 1 })); // step 2 undone: the next is still after 3
    }

    [Fact]
    public void Step_badges_grow_with_the_line_but_stay_readable()
    {
        Assert.Equal(24, Shapes.StepDiameter(1));
        Assert.True(Shapes.StepDiameter(6) > Shapes.StepDiameter(3));
        Assert.Equal(44, Shapes.StepDiameter(40));
    }

    [Fact]
    public void Shapes_survive_a_saved_copy()
    {
        var dir = Path.Combine(Path.GetTempPath(), "marzink-shapes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new HistoryStore(dir);
            var entry = store.Create(DateTime.Now);
            var session = new SessionData { Width = 800, Height = 600 };
            session.Shapes.Add(new ShapeData(ShapeKind.Circle, 10, 20, 110, 70, "#FFE2A93B", 3.5));
            session.Shapes.Add(new ShapeData(ShapeKind.Step, 300, 300, 300, 300, "#FFE2A93B", 3.5, 2));
            HistoryStore.WriteSession(entry, session);
            var back = HistoryStore.ReadSession(entry)!;
            Assert.Equal(session.Shapes, back.Shapes);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
