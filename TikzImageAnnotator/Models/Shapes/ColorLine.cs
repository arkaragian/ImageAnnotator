using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TikzImageAnnotator.Models.Shapes;

/// <summary>
/// A custom control that draws a line with colored circular endpoints.
/// </summary>
public class ColorLine : Control {
    /// <summary>
    /// The starting point of the line.
    /// </summary>
    public required Point StartPoint { get; set; }

    /// <summary>
    /// The ending point of the line.
    /// </summary>
    public required Point EndPoint { get; set; }

    /// <summary>
    /// The stroke thickness of the connecting line.
    /// </summary>
    public double StrokeThickness { get; set; } = 1;

    /// <summary>
    /// The drawing radius of the endpoint circles in pixels.
    /// </summary>
    public double CircleRadius { get; set; } = 5;

    /// <summary>
    /// The fill brush used for the endpoint circles.
    /// </summary>
    public IBrush CircleFill { get; set; } = Brushes.Red;

    /// <summary>
    /// Renders the line stroke and colored endpoint circles onto the drawing context.
    /// </summary>
    /// <param name="context">The Avalonia drawing context.</param>
    public override void Render(DrawingContext context) {
        Pen linePen = new(Brushes.Black, StrokeThickness);
        context.DrawLine(linePen, StartPoint, EndPoint);
        context.DrawEllipse(CircleFill, null, StartPoint, CircleRadius, CircleRadius);
        context.DrawEllipse(CircleFill, null, EndPoint, CircleRadius, CircleRadius);
    }
}
