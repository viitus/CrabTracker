using CrabTracker.Core;
using Xunit;

public class ScrollBarTests
{
    static readonly ScrollBar Bar = new(158, 8, 125);

    [Fact]
    public void EveryPositionSurvivesTheRoundTrip()
    {
        for (var i = 0; i <= 117; i++) Assert.Equal(i, Bar.ScrollAt(Bar.TopOf(i)));
        Assert.Equal(Bar.Track, Bar.TopOf(117) + Bar.Handle, 3);
    }

    [Theory]
    [InlineData(-500, 0)]
    [InlineData(500, 117)]
    public void DraggingPastTheEndsStops(float top, int scroll) => Assert.Equal(scroll, Bar.ScrollAt(top));

    [Fact]
    public void PressingTheHandleDoesNotMoveTheList()
    {
        var y = Bar.TopOf(40) + 3;
        Assert.Equal(40, Bar.ScrollAt(y - Bar.GrabAt(y, 40)));
    }

    [Fact]
    public void PressingTheTrackCentersTheHandleThere()
    {
        Assert.Equal(Bar.Handle / 2, Bar.GrabAt(150, 0));
        Assert.Equal(117, Bar.ScrollAt(157 - Bar.GrabAt(157, 0)));
    }
}
