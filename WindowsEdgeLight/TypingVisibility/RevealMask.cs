using System.Windows;
using System.Windows.Media;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace WindowsEdgeLight;

internal static class RevealMask
{
    /// <summary>
    /// Creates a DrawingBrush that represents the reveal mask for typing visibility, excluding areas around the mouse pointer and caret.
    /// </summary>
    /// <param name="size">The size of the area to cover with the mask.</param>
    /// <param name="mouse">The position of the mouse pointer.</param>
    /// <param name="caret">The position of the caret.</param>
    /// <param name="diameter">The diameter of the holes around the mouse pointer and caret.</param>
    /// <param name="strength">The strength of the reveal effect.</param>
    /// <returns>A DrawingBrush representing the reveal mask, or null if no mask is needed.</returns>
    internal static DrawingBrush? Create(Size size, Point? mouse, Point? caret, double diameter, double strength)
    {
        if (mouse == null && (caret == null || strength <= 0))
            return null;

        var bounds = new Rect(size);
        Geometry visible = new RectangleGeometry(bounds);
        Geometry? mouseHole = mouse is Point pointer ? new EllipseGeometry(pointer, diameter / 2, diameter / 2) : null;
        if (mouseHole != null)
            visible = new CombinedGeometry(GeometryCombineMode.Exclude, visible, mouseHole);

        var drawing = new DrawingGroup();
        if (caret is Point insertion && strength > 0)
        {
            Geometry typingHole = new EllipseGeometry(insertion, diameter / 2, diameter / 2);
            visible = new CombinedGeometry(GeometryCombineMode.Exclude, visible, typingHole);
            if (mouseHole != null)
                typingHole = new CombinedGeometry(GeometryCombineMode.Exclude, typingHole, mouseHole);
            drawing.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromScRgb((float)(1 - strength), 1, 1, 1)), null, typingHole));
        }
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, visible));

        var mask = new DrawingBrush(drawing)
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = bounds,
            Viewport = bounds,
            Stretch = Stretch.None,
            TileMode = TileMode.None
        };
        mask.Freeze();
        return mask;
    }
}
