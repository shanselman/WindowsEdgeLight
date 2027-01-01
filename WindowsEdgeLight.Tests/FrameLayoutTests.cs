using System.Windows;
using Xunit;

namespace WindowsEdgeLight.Tests;

public sealed class FrameLayoutTests
{
    [Fact]
    public void OriginalLookIsReproducible()
    {
        var layout = FrameLayout.Create(1536, 816, thickness: 80, cornerRadius: 100, gap: 20, holeRadius: 70);

        // WPF rounds curved geometry by a few millionths of a pixel.
        Assert.Equal(1496, layout.Geometry.Bounds.Width, 3);
        Assert.Equal(776, layout.Geometry.Bounds.Height, 3);
        Assert.Equal(60, layout.InnerRadius);
        Assert.Equal(76, layout.BlurRadius);
        Assert.Equal(new Rect(-50, -50, 1636, 916), layout.OuterHoverRect);
        Assert.Equal(new Rect(170, 170, 1196, 476), layout.InnerHoverRect);
    }

    [Fact]
    public void SquareFrameWithoutGapReachesTheDisplayCorners()
    {
        var layout = FrameLayout.Create(1536, 816, thickness: 40, cornerRadius: 0, gap: 0, holeRadius: 70);

        Assert.Equal(new Rect(0, 0, 1536, 816), layout.Geometry.Bounds);
        Assert.True(layout.Geometry.FillContains(new Point(1, 1)));
        Assert.True(layout.Geometry.FillContains(new Point(1535, 815)));
        Assert.True(layout.Geometry.FillContains(new Point(39, 400)));
        Assert.False(layout.Geometry.FillContains(new Point(41, 400)));
    }

    [Fact]
    public void ThinFrameStaysUnbrokenAroundLargeCorners()
    {
        const double radius = 200, thickness = 10;
        var layout = FrameLayout.Create(1536, 816, thickness, radius, gap: 0, holeRadius: 70);

        for (int degrees = 0; degrees <= 90; degrees += 5)
        {
            double angle = degrees * Math.PI / 180;
            double middle = radius - (thickness / 2);
            var point = new Point(radius - (middle * Math.Cos(angle)), radius - (middle * Math.Sin(angle)));
            Assert.True(layout.Geometry.FillContains(point), $"gap in the corner at {degrees} degrees");
        }
    }

    [Theory]
    [InlineData(640, 360)]
    [InlineData(100, 50)]
    [InlineData(0, 0)]
    public void LargestSettingsOnSmallWindowsDoNotThrow(double width, double height)
    {
        var layout = FrameLayout.Create(width, height, thickness: 150, cornerRadius: 200, gap: 100, holeRadius: 70);

        var proximity = FrameLayout.Inset(layout.InnerHoverRect, 70);
        Assert.True(proximity.Width >= 0 && proximity.Height >= 0);
    }
}
