using Avalonia.Media.Imaging;
using libGeometry;
using System.Collections.Generic;

namespace TikzImageAnnotator.Models;

/// <summary>
/// Holds the loaded image and its list of annotations.
/// </summary>
public class AnnotatorModel {
    /// <summary>
    /// The path of the image currently being edited.
    /// </summary>
    public string? ImagePath { get; set; }

    /// <summary>
    /// Counter used to generate default annotation names.
    /// </summary>
    public int AnnotationCounter { get; set; }

    /// <summary>
    /// The loaded bitmap image being annotated.
    /// </summary>
    public Bitmap? Image { get; set; }

    /// <summary>
    /// The list of annotations placed on the image.
    /// </summary>
    public List<IAnnotation> Annotations { get; private set; } = [];

    private readonly CoordinatesTransformer _transformer;

    /// <summary>
    /// Initializes a new instance of <see cref="AnnotatorModel"/> with the UI-to-TikZ coordinate transformer.
    /// </summary>
    public AnnotatorModel() {
        _transformer = new() {
            // Root system matches Avalonia/WPF top-left origin with Y growing downward.
            RootSystem = new() {
                DirectionVectors = [
                    new() { Coordinates = [1.0, 0.0] },
                    new() { Coordinates = [0.0, -1.0] }
                ]
            },
            // Secondary system matches TikZ bottom-left origin with Y growing upward.
            SecondarySystem = new() {
                DirectionVectors = [
                    new() { Coordinates = [1.0, 0.0] },
                    new() { Coordinates = [0.0, 1.0] }
                ],
                Location = new() { Coordinates = [0.0, 1.0] }
            }
        };
    }

    /// <summary>
    /// Inserts a node annotation at the specified image and normalized coordinates.
    /// </summary>
    /// <param name="imageCoordinates">Point in canvas/image control coordinates.</param>
    /// <param name="normalizedCoordinates">Point normalized to [0, 1] along each axis.</param>
    public void InsertNode(MathPoint imageCoordinates, MathPoint normalizedCoordinates) {
        NodeAnnotation node = new() {
            NodeImagePoint = imageCoordinates,
            NodeImageNormalizedPoint = normalizedCoordinates,
            NodeTikzPoint = _transformer.TransformToSecondarySystem(normalizedCoordinates),
            Name = $"Node {AnnotationCounter++}"
        };
        Annotations.Add(node);
    }

    /// <summary>
    /// Removes the specified annotation from the model.
    /// </summary>
    /// <param name="annotation">The annotation to remove.</param>
    public void RemoveAnnotation(IAnnotation annotation) {
        _ = Annotations.Remove(annotation);
    }

    /// <summary>
    /// Recalculates image-space coordinates for all annotations after a canvas resize.
    /// </summary>
    /// <param name="size">The new drawing region size.</param>
    public void ResizeAnnotationCoordinates(DoubleSize size) {
        foreach (IAnnotation annotation in Annotations) {
            annotation.ResizeCoordinates(size);
        }
    }

    /// <summary>
    /// Translates the annotation at the given index by the specified pixel offsets.
    /// </summary>
    /// <param name="index">The index of the annotation to move.</param>
    /// <param name="xTranslation">Horizontal delta in pixels.</param>
    /// <param name="yTranslation">Vertical delta in pixels.</param>
    /// <param name="size">The current drawing region size.</param>
    public void TranslateAnnotation(int index, int xTranslation, int yTranslation, DoubleSize size) {
        IAnnotation annotation = Annotations[index];
        annotation.Translate(xTranslation, yTranslation, size);
        Annotations[index] = annotation;
    }
}
