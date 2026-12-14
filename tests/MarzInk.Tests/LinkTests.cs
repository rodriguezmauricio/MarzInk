using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class LinkTests
{
    private static readonly BalloonRect Left = new(0, 0, 100, 50), Right = new(300, 0, 100, 50), Below = new(0, 300, 100, 50);

    [Fact]
    public void A_sideways_link_leaves_the_right_edge_and_ends_on_the_left_edge_with_a_gap()
    {
        var (start, end) = Links.Ends(Left, Right)!.Value;
        Assert.Equal(100 + Links.Gap, start.X, 6);
        Assert.Equal(25, start.Y, 6);
        Assert.Equal(300 - Links.Gap, end.X, 6);
        Assert.Equal(25, end.Y, 6);
    }

    [Fact]
    public void An_up_down_link_leaves_the_bottom_and_ends_on_the_top()
    {
        var (start, end) = Links.Ends(Left, Below)!.Value;
        Assert.Equal(50 + Links.Gap, start.Y, 6);
        Assert.Equal(300 - Links.Gap, end.Y, 6);
    }

    [Fact]
    public void Overlapping_drawings_have_no_room_for_a_link() =>
        Assert.Null(Links.Ends(Left, new BalloonRect(50, 10, 100, 50)));

    [Fact]
    public void The_curve_bends_along_the_main_direction_and_stays_between_its_ends()
    {
        var (c1, c2) = Links.Curve(new BalloonPoint(0, 0), new BalloonPoint(200, 60));
        Assert.Equal(new BalloonPoint(100, 0), c1);
        Assert.Equal(new BalloonPoint(100, 60), c2);
        var (v1, v2) = Links.Curve(new BalloonPoint(0, 0), new BalloonPoint(20, 300));
        Assert.Equal(new BalloonPoint(0, 150), v1);
        Assert.Equal(new BalloonPoint(20, 150), v2);
    }

    [Fact]
    public void The_dot_sits_outside_the_edge_nearest_the_pointer()
    {
        Assert.Equal(new BalloonPoint(100 + Links.DotOut, 20), Links.Dot(Left, new BalloonPoint(95, 20)));
        Assert.Equal(new BalloonPoint(-Links.DotOut, 30), Links.Dot(Left, new BalloonPoint(3, 30)));
        Assert.Equal(new BalloonPoint(50, 50 + Links.DotOut), Links.Dot(Left, new BalloonPoint(50, 48)));
        Assert.Equal(new BalloonPoint(50, -Links.DotOut), Links.Dot(Left, new BalloonPoint(50, 1)));
    }

    [Fact]
    public void A_saved_link_comes_back_the_same()
    {
        var store = new HistoryStore(Path.Combine(Path.GetTempPath(), "marzink-links-" + Guid.NewGuid().ToString("N")));
        try
        {
            var entry = store.Create(new DateTime(2026, 12, 13, 23, 0, 0));
            var session = new SessionData { When = entry.When, Width = 1920, Height = 1080 };
            session.Links.Add(new LinkData(new LinkEnd(LinkEnd.Note, 0), new LinkEnd(LinkEnd.Shape, 2), "#FFFF5B1F", 2.5));
            HistoryStore.WriteSession(entry, session);
            var back = HistoryStore.ReadSession(entry)!;
            Assert.Equal(session.Links, back.Links);
        }
        finally { if (Directory.Exists(store.Directory)) Directory.Delete(store.Directory, true); }
    }
}
