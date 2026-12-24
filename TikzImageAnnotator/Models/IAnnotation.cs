using Avalonia.Controls;
using Avalonia.Media;
using libGeometry;
using System.Collections.Generic;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Common contract for annotations rendered on the canvas and exported to TikZ.
/// </summary>
public interface IAnnotation {
    /// <summary>
    /// The display and TikZ identifier name of the annotation.
    /// </summary>
    string Name { get; set; }

    /// <summary>
    /// Normalized points that cursor snapping can attach to.
    /// </summary>
    List<MathPoint> SnapPoints { get; }

    /// <summary>
    /// Recalculates canvas coordinates based on a new drawing region size.
    /// </summary>
    /// <param name="newSize">The updated canvas dimensions.</param>
    void ResizeCoordinates(DoubleSize newSize);

    /// <summary>
    /// Converts the annotation into an Avalonia <see cref="Geometry"/>.
    /// </summary>
    /// <returns>The geometry representing this annotation.</returns>
    Geometry ToGeometry();

    /// <summary>
    /// Converts the annotation into a drawable <see cref="Control"/> for a canvas.
    /// </summary>
    /// <returns>The control representing this annotation.</returns>
    Control ToShape();

    /// <summary>
    /// Converts the annotation into TikZ source code.
    /// </summary>
    /// <param name="indentation">Optional number of leading spaces.</param>
    /// <returns>Formatted TikZ code for this annotation.</returns>
    string ToCode(uint? indentation);

    /// <summary>
    /// Translates the annotation by the specified canvas pixel offsets.
    /// </summary>
    /// <param name="xTranslation">Horizontal offset in pixels.</param>
    /// <param name="yTranslation">Vertical offset in pixels.</param>
    /// <param name="size">The current drawing region size.</param>
    void Translate(int xTranslation, int yTranslation, DoubleSize size);
}
