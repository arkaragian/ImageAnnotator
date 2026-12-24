using libGeometry;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Builds a <see cref="RectangleAnnotation"/> from two corner points.
/// </summary>
public class RectangleBuilder {
    public required DoubleSize DrawingRegion { get; set; }

    public required CoordinatesTransformer Transformer { get; set; }

    /// <summary>
    /// The first corner point added by the user.
    /// </summary>
    public MathPoint? PointA { get; set; }

    private MathPoint? _pointB;

    public bool HasAllRequiredPoints => PointA is not null && _pointB is not null;

    /// <summary>
    /// Adds the next corner point to the builder.
    /// </summary>
    /// <param name="point">A corner point in canvas coordinates.</param>
    /// <returns>This builder instance.</returns>
    public RectangleBuilder AddPoint(MathPoint point) {
        if (PointA is null) {
            PointA = point;
        } else {
            _pointB = point;
        }

        return this;
    }

    /// <summary>
    /// Builds a <see cref="RectangleAnnotation"/> when both corners are set, then resets the builder.
    /// </summary>
    /// <param name="annotationCounter">Optional numeric suffix for the annotation name.</param>
    /// <returns>The constructed <see cref="RectangleAnnotation"/>, or <c>null</c> if corners are missing.</returns>
    public RectangleAnnotation? Build(int? annotationCounter) {
        if (PointA is null || _pointB is null) {
            return null;
        }

        MathPoint upperLeft = RectanglePointResolver.UpperLeftPoint(PointA, _pointB);
        MathPoint lowerRight = RectanglePointResolver.LowerRightPoint(PointA, _pointB);

        string name = annotationCounter is null ? "Rect" : $"Rect {annotationCounter}";

        MathPoint upperLeftNormalized = new() {
            Coordinates = [
                upperLeft[0] / DrawingRegion.Width,
                upperLeft[1] / DrawingRegion.Height
            ]
        };

        MathPoint lowerRightNormalized = new() {
            Coordinates = [
                lowerRight[0] / DrawingRegion.Width,
                lowerRight[1] / DrawingRegion.Height
            ]
        };

        RectangleAnnotation result = new() {
            UpperLeftNode = new() {
                NodeImagePoint = upperLeft,
                NodeImageNormalizedPoint = upperLeftNormalized,
                NodeTikzPoint = Transformer.TransformToSecondarySystem(upperLeftNormalized)
            },
            LowerRightNode = new() {
                NodeImagePoint = lowerRight,
                NodeImageNormalizedPoint = lowerRightNormalized,
                NodeTikzPoint = Transformer.TransformToSecondarySystem(lowerRightNormalized)
            },
            Name = name
        };

        PointA = null;
        _pointB = null;

        return result;
    }
}
