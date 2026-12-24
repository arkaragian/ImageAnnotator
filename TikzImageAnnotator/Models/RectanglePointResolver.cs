using libGeometry;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Resolves upper-left and lower-right corners from two arbitrary points.
/// </summary>
public class RectanglePointResolver {
    /// <summary>
    /// Returns the upper-left corner derived from two points.
    /// </summary>
    /// <param name="pointA">The first corner point.</param>
    /// <param name="pointB">The second corner point.</param>
    /// <returns>A <see cref="MathPoint"/> with the minimum X and minimum Y coordinates.</returns>
    public static MathPoint UpperLeftPoint(MathPoint pointA, MathPoint pointB) {
        if (pointA[0] < pointB[0]) {
            if (pointA[1] < pointB[1]) {
                return pointA;
            }

            MathPoint point = new() {
                Coordinates = [pointA[0], pointB[1]]
            };
            return point;
        }

        if (pointB[1] < pointA[1]) {
            return pointB;
        }

        MathPoint resolved = new() {
            Coordinates = [pointB[0], pointA[1]]
        };
        return resolved;
    }

    /// <summary>
    /// Returns the lower-right corner derived from two points.
    /// </summary>
    /// <param name="pointA">The first corner point.</param>
    /// <param name="pointB">The second corner point.</param>
    /// <returns>A <see cref="MathPoint"/> with the maximum X and maximum Y coordinates.</returns>
    public static MathPoint LowerRightPoint(MathPoint pointA, MathPoint pointB) {
        if (pointA[1] > pointB[1]) {
            if (pointA[0] > pointB[0]) {
                return pointA;
            }

            MathPoint point = new() {
                Coordinates = [pointB[0], pointA[1]]
            };
            return point;
        }

        if (pointB[0] > pointA[0]) {
            return pointB;
        }

        MathPoint resolved = new() {
            Coordinates = [pointA[0], pointB[1]]
        };
        return resolved;
    }
}
