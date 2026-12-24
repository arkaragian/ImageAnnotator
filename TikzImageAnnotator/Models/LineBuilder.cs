using libGeometry;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Builds a <see cref="LineAnnotation"/> from two image-space points.
/// </summary>
public class LineBuilder {
    public required DoubleSize DrawingRegion { get; set; }

    public required CoordinatesTransformer Transformer { get; set; }

    private MathPoint? _startPoint;
    private MathPoint? _endPoint;

    public MathPoint? StartPoint => _startPoint;

    public MathPoint? EndPoint => _endPoint;

    public bool HasStartPoint => _startPoint is not null;

    public bool HasEndPoint => _endPoint is not null;

    /// <summary>
    /// Sets the starting point of the line being built.
    /// </summary>
    /// <param name="point">The start point in canvas coordinates.</param>
    /// <returns>This builder instance.</returns>
    public LineBuilder WithStartPoint(MathPoint point) {
        _startPoint = point;
        return this;
    }

    /// <summary>
    /// Sets the ending point of the line being built.
    /// </summary>
    /// <param name="point">The end point in canvas coordinates.</param>
    /// <returns>This builder instance.</returns>
    public LineBuilder WithEndPoint(MathPoint point) {
        _endPoint = point;
        return this;
    }

    /// <summary>
    /// Builds a <see cref="LineAnnotation"/> when both endpoints are set, then resets the builder.
    /// </summary>
    /// <param name="annotationCounter">Optional numeric suffix for the annotation name.</param>
    /// <returns>The constructed <see cref="LineAnnotation"/>, or <c>null</c> if endpoints are missing.</returns>
    public LineAnnotation? Build(int? annotationCounter) {
        if (_startPoint is null || _endPoint is null) {
            return null;
        }

        string name = annotationCounter is null ? "Line" : $"Line {annotationCounter}";

        MathPoint startNormalized = new() {
            Coordinates = [
                _startPoint[0] / DrawingRegion.Width,
                _startPoint[1] / DrawingRegion.Height
            ]
        };

        MathPoint endNormalized = new() {
            Coordinates = [
                _endPoint[0] / DrawingRegion.Width,
                _endPoint[1] / DrawingRegion.Height
            ]
        };

        LineAnnotation result = new() {
            StartPoint = new() {
                NodeImagePoint = _startPoint,
                NodeImageNormalizedPoint = startNormalized,
                NodeTikzPoint = Transformer.TransformToSecondarySystem(startNormalized)
            },
            EndPoint = new() {
                NodeImagePoint = _endPoint,
                NodeImageNormalizedPoint = endNormalized,
                NodeTikzPoint = Transformer.TransformToSecondarySystem(endNormalized)
            },
            Name = name
        };

        _startPoint = null;
        _endPoint = null;

        return result;
    }
}
