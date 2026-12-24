using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using libGeometry;
using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using TikzImageAnnotator.Models;
using TikzImageAnnotator.Models.Shapes;
using TikzImageAnnotator.Services;
using TikzImageAnnotator.Tikz;

namespace TikzImageAnnotator.ViewModels;

/// <summary>
/// Tracks whether the canvas is idle or waiting for annotation clicks.
/// </summary>
public enum InputState {
    Idle,
    WaitingForInput
}

/// <summary>
/// Identifies the annotation type currently being inserted.
/// </summary>
public enum InsertionType {
    Node,
    Line,
    Rectangle
}

/// <summary>
/// Main view model driving image display, annotation editing, zoom/pan, and TikZ code generation.
/// </summary>
public partial class MainViewModel : ViewModelBase {
    private const double MinZoom = 0.2;
    private const double MaxZoom = 10.0;
    private const double KeyPanStep = 10.0;
    private const int AnnotationTranslateStep = 5;

    private LineBuilder? _lineBuilder;
    private RectangleBuilder? _rectangleBuilder;

    /// <summary>
    /// The underlying model holding the image and annotations.
    /// </summary>
    public AnnotatorModel Model { get; } = new();

    /// <summary>
    /// Service used to test cursor proximity against annotation snap points.
    /// </summary>
    public CanvasMouseSnapService SnapService { get; } = new();

    /// <summary>
    /// Observable collection of annotations bound to the list panel.
    /// </summary>
    public ObservableCollection<IAnnotation> Annotations { get; } = [];

    /// <summary>
    /// Canvas onto which permanent and transient annotations are drawn.
    /// </summary>
    public Canvas? AnnotationCanvas { get; set; }

    /// <summary>
    /// Canvas onto which the 10x10 reference grid is drawn.
    /// </summary>
    public Canvas? GridCanvas { get; set; }

    /// <summary>
    /// Callback wired by the view to open a native file picker and return the chosen image path.
    /// </summary>
    public Func<CancellationToken, Task<string?>>? PickImageFileAsync { get; set; }

    /// <summary>
    /// Callback invoked after an image loads so the view can schedule grid drawing post-layout.
    /// </summary>
    public Action? OnImageLoaded { get; set; }

    /// <summary>
    /// Preview control shown while placing a multi-point annotation.
    /// </summary>
    public Control? TransientAnnotation { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageDisplayPath))]
    [NotifyCanExecuteChangedFor(nameof(InsertNodeCommand))]
    [NotifyCanExecuteChangedFor(nameof(InsertLineCommand))]
    [NotifyCanExecuteChangedFor(nameof(InsertRectangleCommand))]
    public partial Bitmap? Image { get; set; }

    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial string GeneratedCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Point CursorPosition { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NormalizedCursorX))]
    [NotifyPropertyChangedFor(nameof(NormalizedCursorY))]
    public partial MathPoint NormalizedCursorPosition { get; set; } = new() {
        Coordinates = [0.0, 0.0]
    };

    [ObservableProperty]
    public partial bool IsSnapEnabled { get; set; }

    [ObservableProperty]
    public partial double ZoomScale { get; set; } = 1.0;

    [ObservableProperty]
    public partial double PanX { get; set; }

    [ObservableProperty]
    public partial double PanY { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InsertNodeCommand))]
    [NotifyCanExecuteChangedFor(nameof(InsertLineCommand))]
    [NotifyCanExecuteChangedFor(nameof(InsertRectangleCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteAnnotationCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelInputCommand))]
    public partial InputState CurrentInputState { get; set; } = InputState.Idle;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteAnnotationCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranslateUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranslateDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranslateLeftCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranslateRightCommand))]
    public partial IAnnotation? SelectedAnnotation { get; set; }

    public InsertionType? CurrentInsertionType { get; private set; }

    public string ImageDisplayPath => Model.ImagePath ?? "No Image";

    public double NormalizedCursorX => NormalizedCursorPosition[0];

    public double NormalizedCursorY => NormalizedCursorPosition[1];

    public bool IsWaitingForInput => CurrentInputState is InputState.WaitingForInput;

    public bool IsWaitingForNodeInput => CurrentInsertionType is InsertionType.Node;

    public bool IsWaitingForLineInput => CurrentInsertionType is InsertionType.Line;

    public bool IsWaitingForRectangleInput => CurrentInsertionType is InsertionType.Rectangle;

    private bool CanMakeInsertion => Model.ImagePath is not null && CurrentInputState is InputState.Idle;

    private bool CanDeleteAnnotation => CurrentInputState is InputState.Idle && SelectedAnnotation is not null;

    private bool CanTranslateSelection => SelectedAnnotation is not null;

    /// <summary>
    /// Prompts the user for an image file and loads it into the model.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the file picker operation.</param>
    [RelayCommand]
    private async Task OpenImageAsync(CancellationToken cancellationToken) {
        if (PickImageFileAsync is null) {
            return;
        }

        string? path = await PickImageFileAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(path)) {
            return;
        }

        Exception? error = LoadImage(path);
        if (error is not null) {
            StatusMessage = $"Failed to load image: {error.Message}";
            return;
        }

        StatusMessage = null;
        OnImageLoaded?.Invoke();
    }

    /// <summary>
    /// Loads an image file from disk into the model and updates generated TikZ code.
    /// </summary>
    /// <param name="filename">Path to the image file.</param>
    /// <returns>The exception thrown during loading, or <c>null</c> on success.</returns>
    public Exception? LoadImage(string filename) {
        Bitmap? previous = Model.Image;
        try {
            Bitmap loaded = new(filename);
            Model.Image = loaded;
            Model.ImagePath = filename;
            Image = loaded;
            previous?.Dispose();
        } catch (Exception ex) {
            return ex;
        }

        RegenerateCode();
        return null;
    }

    /// <summary>
    /// Begins inserting a node annotation.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMakeInsertion))]
    private void InsertNode() {
        BeginInsertion(InsertionType.Node);
    }

    /// <summary>
    /// Begins inserting a line annotation.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMakeInsertion))]
    private void InsertLine() {
        BeginInsertion(InsertionType.Line);
    }

    /// <summary>
    /// Begins inserting a rectangle annotation.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMakeInsertion))]
    private void InsertRectangle() {
        BeginInsertion(InsertionType.Rectangle);
    }

    /// <summary>
    /// Cancels any active annotation placement.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsWaitingForInput))]
    private void CancelInput() {
        ClearTransientAnnotation();
        CurrentInputState = InputState.Idle;
        CurrentInsertionType = null;
        _lineBuilder = null;
        _rectangleBuilder = null;
        StatusMessage = null;
    }

    /// <summary>
    /// Deletes the currently selected annotation and redraws the canvas.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDeleteAnnotation))]
    private void DeleteAnnotation() {
        if (SelectedAnnotation is null) {
            return;
        }

        IAnnotation target = SelectedAnnotation;
        Model.RemoveAnnotation(target);
        _ = Annotations.Remove(target);
        SelectedAnnotation = null;
        SnapService.Annotations = Model.Annotations;
        DrawAnnotations(AnnotationCanvas);
    }

    /// <summary>
    /// Moves the selected annotation upward by a fixed step.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanTranslateSelection))]
    private void TranslateUp() {
        TranslateSelected(0, -AnnotationTranslateStep);
    }

    /// <summary>
    /// Moves the selected annotation downward by a fixed step.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanTranslateSelection))]
    private void TranslateDown() {
        TranslateSelected(0, AnnotationTranslateStep);
    }

    /// <summary>
    /// Moves the selected annotation left by a fixed step.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanTranslateSelection))]
    private void TranslateLeft() {
        TranslateSelected(-AnnotationTranslateStep, 0);
    }

    /// <summary>
    /// Moves the selected annotation right by a fixed step.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanTranslateSelection))]
    private void TranslateRight() {
        TranslateSelected(AnnotationTranslateStep, 0);
    }

    /// <summary>
    /// Zooms the canvas in by a fixed increment.
    /// </summary>
    [RelayCommand]
    private void ZoomIn() {
        double next = Math.Min(MaxZoom, ZoomScale + 0.1);
        ZoomScale = next;
    }

    /// <summary>
    /// Zooms the canvas out by a fixed increment.
    /// </summary>
    [RelayCommand]
    private void ZoomOut() {
        double next = Math.Max(MinZoom, ZoomScale - 0.1);
        ZoomScale = next;
    }

    /// <summary>
    /// Pans the canvas upward.
    /// </summary>
    [RelayCommand]
    private void CanvasTranslateUp() {
        PanY -= KeyPanStep;
    }

    /// <summary>
    /// Pans the canvas downward.
    /// </summary>
    [RelayCommand]
    private void CanvasTranslateDown() {
        PanY += KeyPanStep;
    }

    /// <summary>
    /// Pans the canvas left.
    /// </summary>
    [RelayCommand]
    private void CanvasTranslateLeft() {
        PanX -= KeyPanStep;
    }

    /// <summary>
    /// Pans the canvas right.
    /// </summary>
    [RelayCommand]
    private void CanvasTranslateRight() {
        PanX += KeyPanStep;
    }

    /// <summary>
    /// Toggles cursor snapping on or off.
    /// </summary>
    [RelayCommand]
    private void ToggleSnap() {
        IsSnapEnabled = !IsSnapEnabled;
    }

    /// <summary>
    /// Applies a multiplicative zoom centered around a pointer position in container coordinates.
    /// </summary>
    /// <param name="zoomFactor">Scale multiplier (for example, 1.1 or 1 / 1.1).</param>
    /// <param name="center">Pointer position relative to the transformed container.</param>
    public void ZoomAt(double zoomFactor, Point center) {
        double oldScale = ZoomScale;
        double newScale = oldScale * zoomFactor;
        if (newScale is < MinZoom or > MaxZoom) {
            return;
        }

        double scaleDelta = oldScale - newScale;
        double offsetX = center.X * scaleDelta;
        double offsetY = center.Y * scaleDelta;

        ZoomScale = newScale;
        PanX += offsetX;
        PanY += offsetY;
    }

    /// <summary>
    /// Pans the canvas by the specified pointer drag delta.
    /// </summary>
    /// <param name="deltaX">Horizontal drag distance in pixels.</param>
    /// <param name="deltaY">Vertical drag distance in pixels.</param>
    public void PanBy(double deltaX, double deltaY) {
        PanX += deltaX;
        PanY += deltaY;
    }

    /// <summary>
    /// Transitions the view model into waiting-for-input state for the given annotation type.
    /// </summary>
    /// <param name="insertion">The annotation type to place.</param>
    public void BeginInsertion(InsertionType insertion) {
        StatusMessage = insertion switch {
            InsertionType.Node => "Click on image to insert node",
            InsertionType.Line => "Click on first location",
            InsertionType.Rectangle => "Click on the first point",
            _ => throw new InvalidOperationException("Invalid insertion type.")
        };

        CurrentInsertionType = insertion;
        CurrentInputState = InputState.WaitingForInput;
    }

    /// <summary>
    /// Inserts a node annotation at the given canvas point.
    /// </summary>
    /// <param name="imagePoint">Canvas coordinates of the click.</param>
    public void InsertNodeAt(MathPoint imagePoint) {
        if (AnnotationCanvas is null || AnnotationCanvas.Bounds.Width <= 0 || AnnotationCanvas.Bounds.Height <= 0) {
            return;
        }

        MathPoint normalizedPoint = new() {
            Coordinates = [
                imagePoint[0] / AnnotationCanvas.Bounds.Width,
                imagePoint[1] / AnnotationCanvas.Bounds.Height
            ]
        };

        Model.InsertNode(imagePoint, normalizedPoint);
        Annotations.Add(Model.Annotations[^1]);
        FinishInsertion();
    }

    /// <summary>
    /// Records the next endpoint for a line annotation and commits it once two points are chosen.
    /// </summary>
    /// <param name="point">Canvas coordinates of the click.</param>
    public void InsertLineAt(MathPoint point) {
        if (AnnotationCanvas is null || AnnotationCanvas.Bounds.Width <= 0 || AnnotationCanvas.Bounds.Height <= 0) {
            return;
        }

        _lineBuilder ??= new LineBuilder {
            DrawingRegion = new DoubleSize {
                Width = AnnotationCanvas.Bounds.Width,
                Height = AnnotationCanvas.Bounds.Height
            },
            Transformer = CreateTikzTransformer()
        };

        if (!_lineBuilder.HasStartPoint) {
            _ = _lineBuilder.WithStartPoint(point);
            StatusMessage = "Enter second point";
            return;
        }

        _ = _lineBuilder.WithEndPoint(point);
        LineAnnotation? line = _lineBuilder.Build(Model.AnnotationCounter++);
        if (line is null) {
            StatusMessage = "Could not build line annotation.";
            CurrentInputState = InputState.Idle;
            CurrentInsertionType = null;
            return;
        }

        Model.Annotations.Add(line);
        Annotations.Add(line);
        FinishInsertion();
    }

    /// <summary>
    /// Records the next corner for a rectangle annotation and commits it once two corners are chosen.
    /// </summary>
    /// <param name="point">Canvas coordinates of the click.</param>
    public void InsertRectangleAt(MathPoint point) {
        if (AnnotationCanvas is null || AnnotationCanvas.Bounds.Width <= 0 || AnnotationCanvas.Bounds.Height <= 0) {
            return;
        }

        _rectangleBuilder ??= new RectangleBuilder {
            DrawingRegion = new DoubleSize {
                Width = AnnotationCanvas.Bounds.Width,
                Height = AnnotationCanvas.Bounds.Height
            },
            Transformer = CreateTikzTransformer()
        };

        if (!_rectangleBuilder.HasAllRequiredPoints) {
            _ = _rectangleBuilder.AddPoint(point);
        }

        if (!_rectangleBuilder.HasAllRequiredPoints) {
            StatusMessage = "Enter second point";
            return;
        }

        RectangleAnnotation? rectangle = _rectangleBuilder.Build(Model.AnnotationCounter++);
        if (rectangle is null) {
            StatusMessage = "Could not build rectangle annotation.";
            CurrentInputState = InputState.Idle;
            CurrentInsertionType = null;
            return;
        }

        Model.Annotations.Add(rectangle);
        Annotations.Add(rectangle);
        FinishInsertion();
    }

    /// <summary>
    /// Updates cursor coordinates, renders any in-progress transient preview, and reports snap state.
    /// </summary>
    /// <param name="position">Pointer position relative to the image control.</param>
    /// <param name="controlSize">Rendered size of the image control.</param>
    /// <returns><c>true</c> if snapping is enabled and the cursor is within snap tolerance.</returns>
    public bool UpdateCursorPosition(Point position, Size controlSize) {
        ClearTransientAnnotation();

        if (IsWaitingForInput && CurrentInsertionType is not InsertionType.Node) {
            UpdateTransientPreview(position);
        }

        CursorPosition = position;
        if (controlSize.Width > 0 && controlSize.Height > 0) {
            NormalizedCursorPosition = NormalizePoint(position, controlSize);
        }

        bool snapped = IsSnapEnabled && SnapService.TrySnap(NormalizedCursorPosition, tolerance: 0.15);
        return snapped;
    }

    /// <summary>
    /// Removes any active transient preview shape from the annotation canvas.
    /// </summary>
    public void ClearTransientAnnotation() {
        if (TransientAnnotation is not null) {
            _ = AnnotationCanvas?.Children.Remove(TransientAnnotation);
            TransientAnnotation = null;
        }
    }

    /// <summary>
    /// Resizes stored annotation coordinates to match a new canvas size and redraws them.
    /// </summary>
    /// <param name="newWidth">New rendered width of the annotation canvas.</param>
    /// <param name="newHeight">New rendered height of the annotation canvas.</param>
    public void UpdateCoordinates(double newWidth, double newHeight) {
        if (newWidth <= 0 || newHeight <= 0) {
            return;
        }

        DoubleSize size = new() {
            Width = newWidth,
            Height = newHeight
        };

        Model.ResizeAnnotationCoordinates(size);
        DrawAnnotations(AnnotationCanvas);
    }

    /// <summary>
    /// Clears and redraws all annotations onto the provided canvas and refreshes the TikZ output.
    /// </summary>
    /// <param name="canvas">The target annotation canvas.</param>
    public void DrawAnnotations(Canvas? canvas) {
        if (canvas is null || canvas.Bounds.Width <= 0 || canvas.Bounds.Height <= 0) {
            return;
        }

        canvas.Children.Clear();
        foreach (IAnnotation annotation in Model.Annotations) {
            canvas.Children.Add(annotation.ToShape());
        }

        RegenerateCode();
    }

    /// <summary>
    /// Draws a 10x10 dashed reference grid across the given canvas.
    /// </summary>
    /// <param name="canvas">The target grid canvas.</param>
    public static void DrawGrid(Canvas? canvas) {
        if (canvas is null) {
            return;
        }

        double width = canvas.Bounds.Width;
        double height = canvas.Bounds.Height;
        if (width <= 0 || height <= 0) {
            return;
        }

        canvas.Children.Clear();
        const double dashLength = 3.0;

        for (int i = 1; i < 10; i++) {
            double x = Math.Floor(width * i * 0.1);
            Line vertical = new() {
                StartPoint = new Point(x, 0),
                EndPoint = new Point(x, height),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                StrokeDashArray = new AvaloniaList<double> { dashLength, dashLength }
            };
            canvas.Children.Add(vertical);
        }

        for (int i = 1; i < 10; i++) {
            double y = Math.Floor(height * i * 0.1);
            Line horizontal = new() {
                StartPoint = new Point(0, y),
                EndPoint = new Point(width, y),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                StrokeDashArray = new AvaloniaList<double> { dashLength, dashLength }
            };
            canvas.Children.Add(horizontal);
        }
    }

    /// <summary>
    /// Converts a top-left canvas point into a bottom-left normalized TikZ coordinate.
    /// </summary>
    /// <param name="point">Point in top-left control coordinates.</param>
    /// <param name="controlSize">Rendered dimensions of the control.</param>
    /// <returns>Normalized coordinates with origin at the bottom-left.</returns>
    public static MathPoint NormalizePoint(Point point, Size controlSize) {
        MathPoint normalized = new() {
            Coordinates = [
                point.X / controlSize.Width,
                ((point.Y / controlSize.Height) * -1) + 1
            ]
        };
        return normalized;
    }

    /// <summary>
    /// Regenerates the TikZ code string from the current image path and annotations.
    /// </summary>
    private void RegenerateCode() {
        if (Model.ImagePath is null) {
            GeneratedCode = string.Empty;
            return;
        }

        CodeGenerator generator = new() {
            ImagePath = Model.ImagePath,
            Annotations = Model.Annotations
        };
        GeneratedCode = generator.GenerateCode();
    }

    /// <summary>
    /// Updates the transient line or rectangle preview control while the user moves the pointer.
    /// </summary>
    /// <param name="position">Current pointer position on the canvas.</param>
    private void UpdateTransientPreview(Point position) {
        if (CurrentInsertionType is InsertionType.Rectangle && _rectangleBuilder?.PointA is not null) {
            MathPoint pointB = new() { Coordinates = [position.X, position.Y] };
            MathPoint upperLeft = RectanglePointResolver.UpperLeftPoint(_rectangleBuilder.PointA, pointB);
            MathPoint lowerRight = RectanglePointResolver.LowerRightPoint(_rectangleBuilder.PointA, pointB);
            MathPoint zero = new() { Coordinates = [0, 0] };

            RectangleAnnotation preview = new() {
                UpperLeftNode = new() {
                    NodeImagePoint = upperLeft,
                    NodeImageNormalizedPoint = zero,
                    NodeTikzPoint = zero
                },
                LowerRightNode = new() {
                    NodeImagePoint = lowerRight,
                    NodeImageNormalizedPoint = zero,
                    NodeTikzPoint = zero
                }
            };
            TransientAnnotation = preview.ToShape();
        } else if (CurrentInsertionType is InsertionType.Line && _lineBuilder?.StartPoint is not null) {
            TransientAnnotation = new ColorLine {
                StartPoint = new Point(_lineBuilder.StartPoint[0], _lineBuilder.StartPoint[1]),
                EndPoint = position,
                StrokeThickness = 2
            };
        }

        if (TransientAnnotation is not null) {
            AnnotationCanvas?.Children.Add(TransientAnnotation);
        }
    }

    /// <summary>
    /// Completes an insertion, resets input state, refreshes snap targets, and redraws annotations.
    /// </summary>
    private void FinishInsertion() {
        StatusMessage = null;
        CurrentInsertionType = null;
        CurrentInputState = InputState.Idle;
        SnapService.Annotations = Model.Annotations;
        DrawAnnotations(AnnotationCanvas);
    }

    /// <summary>
    /// Translates the currently selected annotation by the given pixel offsets.
    /// </summary>
    /// <param name="deltaX">Horizontal offset in pixels.</param>
    /// <param name="deltaY">Vertical offset in pixels.</param>
    private void TranslateSelected(int deltaX, int deltaY) {
        if (SelectedAnnotation is null || AnnotationCanvas is null) {
            return;
        }

        int index = Model.Annotations.IndexOf(SelectedAnnotation);
        if (index < 0) {
            return;
        }

        DoubleSize region = new() {
            Width = AnnotationCanvas.Bounds.Width,
            Height = AnnotationCanvas.Bounds.Height
        };

        Model.TranslateAnnotation(index, deltaX, deltaY, region);
        DrawAnnotations(AnnotationCanvas);
    }

    /// <summary>
    /// Creates the standard UI-to-TikZ coordinate transformer shared by annotation builders.
    /// </summary>
    /// <returns>A configured <see cref="CoordinatesTransformer"/>.</returns>
    private static CoordinatesTransformer CreateTikzTransformer() {
        CoordinatesTransformer transformer = new() {
            RootSystem = new() {
                DirectionVectors = [
                    new() { Coordinates = [1.0, 0.0] },
                    new() { Coordinates = [0.0, -1.0] }
                ]
            },
            SecondarySystem = new() {
                DirectionVectors = [
                    new() { Coordinates = [1.0, 0.0] },
                    new() { Coordinates = [0.0, 1.0] }
                ],
                Location = new() { Coordinates = [0.0, 1.0] }
            }
        };
        return transformer;
    }
}
