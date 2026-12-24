using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using libGeometry;
using System.Collections.Generic;
using System.Text;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Represents a rectangle annotation defined by upper-left and lower-right nodes.
/// </summary>
public class RectangleAnnotation : IAnnotation {
    public string Name { get; set; } = "Rectangle";
    public required NodeAnnotation UpperLeftNode { get; set; }
    public required NodeAnnotation LowerRightNode { get; set; }

    public List<MathPoint> SnapPoints => [UpperLeftNode.SnapPoints[0], LowerRightNode.SnapPoints[0]];

    /// <summary>
    /// Recalculates canvas coordinates for both corners after a resize.
    /// </summary>
    /// <param name="newSize">The updated canvas size.</param>
    public void ResizeCoordinates(DoubleSize newSize) {
        UpperLeftNode.ResizeCoordinates(newSize);
        LowerRightNode.ResizeCoordinates(newSize);
    }

    /// <summary>
    /// Generates the TikZ <c>\draw ... rectangle ...</c> statement for this annotation.
    /// </summary>
    /// <param name="indentation">Optional number of leading spaces.</param>
    /// <returns>The formatted TikZ snippet.</returns>
    public string ToCode(uint? indentation) {
        StringBuilder builder = new();
        if (indentation is not null) {
            _ = builder.Append(' ', (int)indentation.Value);
        }

        string snippet = $"""\draw {LowerRightNode.ToTikzPointCoordinates()} rectangle {UpperLeftNode.ToTikzPointCoordinates()};""";
        _ = builder.Append(snippet);
        string result = builder.ToString();
        return result;
    }

    /// <summary>
    /// Converts this rectangle into a <see cref="RectangleGeometry"/>.
    /// </summary>
    /// <returns>A rectangle geometry spanning the two corners.</returns>
    public Geometry ToGeometry() {
        Point upperLeft = new(UpperLeftNode.NodeImagePoint[0], UpperLeftNode.NodeImagePoint[1]);
        Point lowerRight = new(LowerRightNode.NodeImagePoint[0], LowerRightNode.NodeImagePoint[1]);
        Rect rect = new(upperLeft, lowerRight);
        RectangleGeometry geometry = new(rect);
        return geometry;
    }

    /// <summary>
    /// Converts this rectangle into a drawable <see cref="Path"/> control.
    /// </summary>
    /// <returns>A green-stroked <see cref="Path"/> ready to be placed on a canvas.</returns>
    public Control ToShape() {
        Path shape = new() {
            Data = ToGeometry(),
            Stroke = Brushes.Green,
            StrokeThickness = 2
        };
        return shape;
    }

    /// <summary>
    /// Translates the rectangle annotation (not yet implemented).
    /// </summary>
    /// <param name="xTranslation">Horizontal delta in pixels.</param>
    /// <param name="yTranslation">Vertical delta in pixels.</param>
    /// <param name="size">The current drawing region size.</param>
    public void Translate(int xTranslation, int yTranslation, DoubleSize size) {
    }
}
