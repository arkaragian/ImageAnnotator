using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using libGeometry;
using System.Collections.Generic;
using System.Text;
using TikzImageAnnotator.Models.Shapes;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Represents a line annotation connecting two nodes.
/// </summary>
public class LineAnnotation : IAnnotation {
    public string Name { get; set; } = "Line";
    public required NodeAnnotation StartPoint { get; set; }
    public required NodeAnnotation EndPoint { get; set; }

    public List<MathPoint> SnapPoints => [StartPoint.SnapPoints[0], EndPoint.SnapPoints[0]];

    /// <summary>
    /// Recalculates canvas coordinates for both endpoints after a resize.
    /// </summary>
    /// <param name="newSize">The updated canvas size.</param>
    public void ResizeCoordinates(DoubleSize newSize) {
        StartPoint.ResizeCoordinates(newSize);
        EndPoint.ResizeCoordinates(newSize);
    }

    /// <summary>
    /// Generates the TikZ <c>\draw</c> line statement for this annotation.
    /// </summary>
    /// <param name="indentation">Optional number of leading spaces.</param>
    /// <returns>The formatted TikZ snippet.</returns>
    public string ToCode(uint? indentation) {
        StringBuilder builder = new();
        if (indentation is not null) {
            _ = builder.Append(' ', (int)indentation.Value);
        }

        string snippet = $"""\draw {StartPoint.ToTikzPointCoordinates()} -- {EndPoint.ToTikzPointCoordinates()};""";
        _ = builder.Append(snippet);
        string result = builder.ToString();
        return result;
    }

    /// <summary>
    /// Converts the line and its endpoints into a composite geometry.
    /// </summary>
    /// <returns>A <see cref="GeometryGroup"/> containing the line and endpoints.</returns>
    public Geometry ToGeometry() {
        Point start = new(StartPoint.NodeImagePoint[0], StartPoint.NodeImagePoint[1]);
        Point end = new(EndPoint.NodeImagePoint[0], EndPoint.NodeImagePoint[1]);

        GeometryGroup group = new();
        group.Children.Add(StartPoint.ToGeometry());
        group.Children.Add(new LineGeometry(start, end));
        group.Children.Add(EndPoint.ToGeometry());
        return group;
    }

    /// <summary>
    /// Converts this line into a drawable <see cref="ColorLine"/> control.
    /// </summary>
    /// <returns>A <see cref="ColorLine"/> ready to be placed on a canvas.</returns>
    public Control ToShape() {
        Point start = new(StartPoint.NodeImagePoint[0], StartPoint.NodeImagePoint[1]);
        Point end = new(EndPoint.NodeImagePoint[0], EndPoint.NodeImagePoint[1]);

        ColorLine shape = new() {
            StartPoint = start,
            EndPoint = end,
            StrokeThickness = 2
        };
        return shape;
    }

    /// <summary>
    /// Translates the line annotation (not yet implemented).
    /// </summary>
    /// <param name="xTranslation">Horizontal delta in pixels.</param>
    /// <param name="yTranslation">Vertical delta in pixels.</param>
    /// <param name="size">The current drawing region size.</param>
    public void Translate(int xTranslation, int yTranslation, DoubleSize size) {
    }
}
