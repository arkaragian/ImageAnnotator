using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using libGeometry;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Represents a single labeled node annotation on the image.
/// </summary>
public class NodeAnnotation : IAnnotation {
    /// <summary>
    /// The name of the node.
    /// </summary>
    public string Name { get; set; } = "Node";

    /// <summary>
    /// Optional label text inside the TikZ node.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The location of the node in canvas pixel coordinates.
    /// </summary>
    public required MathPoint NodeImagePoint { get; set; }

    /// <summary>
    /// The normalized image coordinates in [0, 1].
    /// </summary>
    public required MathPoint NodeImageNormalizedPoint { get; set; }

    /// <summary>
    /// The coordinates in the TikZ bottom-left coordinate system.
    /// </summary>
    public required MathPoint NodeTikzPoint { get; set; }

    public List<MathPoint> SnapPoints => [NodeImageNormalizedPoint];

    /// <summary>
    /// Recalculates the canvas pixel coordinates from the normalized point.
    /// </summary>
    /// <param name="newSize">The new canvas size.</param>
    public void ResizeCoordinates(DoubleSize newSize) {
        NodeImagePoint[0] = NodeImageNormalizedPoint[0] * newSize.Width;
        NodeImagePoint[1] = NodeImageNormalizedPoint[1] * newSize.Height;
    }

    /// <summary>
    /// Formats the TikZ coordinates as a coordinate tuple string.
    /// </summary>
    /// <returns>A formatted TikZ coordinate string such as <c>( 0.500, 0.500 )</c>.</returns>
    public string ToTikzPointCoordinates() {
        string x = NodeTikzPoint[0].ToString("F3", CultureInfo.InvariantCulture);
        string y = NodeTikzPoint[1].ToString("F3", CultureInfo.InvariantCulture);
        string formatted = $"( {x}, {y} )";
        return formatted;
    }

    /// <summary>
    /// Generates the TikZ <c>\node</c> statement for this annotation.
    /// </summary>
    /// <param name="indentation">Optional number of leading spaces.</param>
    /// <returns>The formatted TikZ snippet.</returns>
    public string ToCode(uint? indentation) {
        StringBuilder builder = new();
        if (indentation is not null) {
            _ = builder.Append(' ', (int)indentation.Value);
        }

        string noSpacesName = Name.Replace(" ", "");
        string x = NodeTikzPoint[0].ToString("F3", CultureInfo.InvariantCulture);
        string y = NodeTikzPoint[1].ToString("F3", CultureInfo.InvariantCulture);

        string snippet = $$"""
            \node[anchor=south west,inner sep=0] ({{noSpacesName}})
                at (
                    {{x}},
                    {{y}}
                ) { {{Text}} };
            """;

        _ = builder.Append(snippet);
        string result = builder.ToString();
        return result;
    }

    /// <summary>
    /// Converts this node into an ellipse geometry centered on its image point.
    /// </summary>
    /// <returns>An <see cref="EllipseGeometry"/> representing the node.</returns>
    public Geometry ToGeometry() {
        Rect bounds = new(NodeImagePoint[0] - 5, NodeImagePoint[1] - 5, 10, 10);
        EllipseGeometry geometry = new(bounds);
        return geometry;
    }

    /// <summary>
    /// Converts this node into a canvas-positioned ellipse control.
    /// </summary>
    /// <returns>An <see cref="Ellipse"/> positioned at the node location.</returns>
    public Control ToShape() {
        const double size = 10;
        Ellipse ellipse = new() {
            Stroke = Brushes.Black,
            Fill = Brushes.DarkBlue,
            Width = size,
            Height = size
        };
        Canvas.SetLeft(ellipse, NodeImagePoint[0] - (size / 2.0));
        Canvas.SetTop(ellipse, NodeImagePoint[1] - (size / 2.0));
        return ellipse;
    }

    /// <summary>
    /// Translates the node in canvas pixels and updates its normalized coordinates.
    /// </summary>
    /// <param name="xTranslation">Horizontal delta in pixels.</param>
    /// <param name="yTranslation">Vertical delta in pixels.</param>
    /// <param name="size">The current drawing region size.</param>
    public void Translate(int xTranslation, int yTranslation, DoubleSize size) {
        NodeImagePoint[0] += xTranslation;
        NodeImagePoint[1] += yTranslation;

        NodeImageNormalizedPoint[0] = NodeImagePoint[0] / size.Width;
        NodeImageNormalizedPoint[1] = NodeImagePoint[1] / size.Height;
    }
}
