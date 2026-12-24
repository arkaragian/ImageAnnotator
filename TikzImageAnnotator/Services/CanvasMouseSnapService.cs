using libGeometry;
using System;
using System.Collections.Generic;
using TikzImageAnnotator.Models;

namespace TikzImageAnnotator.Services;

/// <summary>
/// Determines whether a cursor position is within snap tolerance of any annotation point.
/// </summary>
public class CanvasMouseSnapService {
    /// <summary>
    /// The annotations whose snap points are tested.
    /// </summary>
    public List<IAnnotation> Annotations { get; set; } = [];

    /// <summary>
    /// Checks whether <paramref name="currentMousePoint"/> lies within <paramref name="tolerance"/> of any snap point.
    /// </summary>
    /// <param name="currentMousePoint">The normalized cursor coordinates.</param>
    /// <param name="tolerance">Maximum Euclidean distance in normalized coordinates.</param>
    /// <returns><c>true</c> if a snap point is within tolerance; otherwise <c>false</c>.</returns>
    public bool TrySnap(MathPoint currentMousePoint, double tolerance) {
        foreach (IAnnotation annotation in Annotations) {
            foreach (MathPoint point in annotation.SnapPoints) {
                double dx = point[0] - currentMousePoint[0];
                double dy = point[1] - currentMousePoint[1];
                double distance = Math.Sqrt((dx * dx) + (dy * dy));

                if (distance < tolerance) {
                    return true;
                }
            }
        }

        return false;
    }
}
