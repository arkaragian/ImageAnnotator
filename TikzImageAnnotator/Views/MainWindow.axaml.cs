using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using libGeometry;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TikzImageAnnotator.ViewModels;

namespace TikzImageAnnotator.Views;

/// <summary>
/// Main application window hosting the image viewport, annotation list, and TikZ output.
/// </summary>
public partial class MainWindow : Window {
    private static readonly Cursor CrossCursor = new(StandardCursorType.Cross);
    private static readonly Cursor WaitCursor = new(StandardCursorType.Wait);

    private Point? _lastDragPosition;
    private bool _isDragging;

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>
    /// Initializes the window and registers tunneling pointer handlers for right-click panning.
    /// </summary>
    public MainWindow() {
        InitializeComponent();

        ViewportBorder.AddHandler(PointerPressedEvent, ViewportBorder_PointerPressed, RoutingStrategies.Tunnel);
        ViewportBorder.AddHandler(PointerReleasedEvent, ViewportBorder_PointerReleased, RoutingStrategies.Tunnel);
        ViewportBorder.AddHandler(PointerMovedEvent, ViewportBorder_PointerMoved, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Wires view callbacks and canvas references when the window's <see cref="MainViewModel"/> is attached.
    /// </summary>
    /// <param name="e">Event arguments for the data context change.</param>
    protected override void OnDataContextChanged(EventArgs e) {
        base.OnDataContextChanged(e);

        if (ViewModel is null) {
            return;
        }

        ViewModel.AnnotationCanvas = AnnotationCanvas;
        ViewModel.GridCanvas = GridCanvas;
        ViewModel.PickImageFileAsync = PickImageFileAsync;
        ViewModel.OnImageLoaded = ScheduleRedrawGrid;
    }

    /// <summary>
    /// Opens a native file picker filtered to supported image formats.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel after the picker completes.</param>
    /// <returns>The local path of the selected image file, or <c>null</c> if cancelled.</returns>
    private async Task<string?> PickImageFileAsync(CancellationToken cancellationToken) {
        FilePickerOpenOptions options = new() {
            Title = "Select a picture",
            AllowMultiple = false,
            FileTypeFilter = [
                new FilePickerFileType("Supported images") {
                    Patterns = ["*.jpg", "*.jpeg", "*.png", "*.bmp"]
                }
            ]
        };

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(options);
        cancellationToken.ThrowIfCancellationRequested();

        if (files.Count == 0) {
            return null;
        }

        string? localPath = files[0].TryGetLocalPath();
        return localPath;
    }

    /// <summary>
    /// Schedules a grid redraw after the layout pass finishes for a newly loaded image.
    /// </summary>
    private void ScheduleRedrawGrid() {
        Dispatcher.UIThread.Post(() => MainViewModel.DrawGrid(GridCanvas), DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Handles left-click annotation placement on the annotation canvas.
    /// </summary>
    /// <param name="sender">The annotation canvas.</param>
    /// <param name="e">Pointer press event arguments.</param>
    private void AnnotationCanvas_PointerPressed(object? sender, PointerPressedEventArgs e) {
        if (ViewModel is null || !ViewModel.IsWaitingForInput) {
            return;
        }

        PointerPoint point = e.GetCurrentPoint(AnnotationCanvas);
        if (!point.Properties.IsLeftButtonPressed) {
            return;
        }

        HandleCanvasClick(point.Position);
        e.Handled = true;
    }

    /// <summary>
    /// Tracks cursor coordinates, updates transient annotation previews, and reflects snap state in the cursor.
    /// </summary>
    /// <param name="sender">The annotation canvas.</param>
    /// <param name="e">Pointer move event arguments.</param>
    private void AnnotationCanvas_PointerMoved(object? sender, PointerEventArgs e) {
        if (ViewModel is null) {
            return;
        }

        Point position = e.GetPosition(ImageDisplayControl);
        bool snapped = ViewModel.UpdateCursorPosition(position, ImageDisplayControl.Bounds.Size);
        AnnotationCanvas.Cursor = snapped ? WaitCursor : CrossCursor;
    }

    /// <summary>
    /// Recalculates annotation positions and redraws the grid when the canvas size changes.
    /// </summary>
    /// <param name="sender">The annotation canvas.</param>
    /// <param name="e">Size change event arguments.</param>
    private void AnnotationCanvas_SizeChanged(object? sender, SizeChangedEventArgs e) {
        if (ViewModel is null) {
            return;
        }

        ViewModel.UpdateCoordinates(e.NewSize.Width, e.NewSize.Height);
        MainViewModel.DrawGrid(GridCanvas);
    }

    /// <summary>
    /// Zooms the canvas in or out around the pointer position on mouse-wheel scroll.
    /// </summary>
    /// <param name="sender">The viewport border.</param>
    /// <param name="e">Pointer wheel event arguments.</param>
    private void ViewportBorder_PointerWheelChanged(object? sender, PointerWheelEventArgs e) {
        if (ViewModel is null) {
            return;
        }

        Point mousePos = e.GetPosition(GridRowContainer);
        double zoomFactor = e.Delta.Y > 0 ? 1.1 : 1.0 / 1.1;
        ViewModel.ZoomAt(zoomFactor, mousePos);
        e.Handled = true;
    }

    /// <summary>
    /// Begins right-click dragging of the image viewport and captures the pointer.
    /// </summary>
    /// <param name="sender">The viewport border.</param>
    /// <param name="e">Pointer press event arguments.</param>
    private void ViewportBorder_PointerPressed(object? sender, PointerPressedEventArgs e) {
        PointerPoint current = e.GetCurrentPoint(this);
        if (!current.Properties.IsRightButtonPressed) {
            return;
        }

        _isDragging = true;
        _lastDragPosition = current.Position;
        e.Pointer.Capture(ViewportBorder);
        e.Handled = true;
    }

    /// <summary>
    /// Ends right-click dragging and releases pointer capture.
    /// </summary>
    /// <param name="sender">The viewport border.</param>
    /// <param name="e">Pointer release event arguments.</param>
    private void ViewportBorder_PointerReleased(object? sender, PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

        _isDragging = false;
        _lastDragPosition = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    /// <summary>
    /// Translates the viewport by pointer movement deltas while right-click dragging.
    /// </summary>
    /// <param name="sender">The viewport border.</param>
    /// <param name="e">Pointer move event arguments.</param>
    private void ViewportBorder_PointerMoved(object? sender, PointerEventArgs e) {
        if (!_isDragging || !_lastDragPosition.HasValue || ViewModel is null) {
            return;
        }

        Point currentPosition = e.GetPosition(this);
        double deltaX = currentPosition.X - _lastDragPosition.Value.X;
        double deltaY = currentPosition.Y - _lastDragPosition.Value.Y;

        ViewModel.PanBy(deltaX, deltaY);
        _lastDragPosition = currentPosition;
        e.Handled = true;
    }

    /// <summary>
    /// Dispatches a canvas click to the active annotation insertion flow.
    /// </summary>
    /// <param name="canvasPoint">Click location in annotation canvas coordinates.</param>
    private void HandleCanvasClick(Point canvasPoint) {
        if (ViewModel is null) {
            return;
        }

        MathPoint mathPoint = new() {
            Coordinates = [canvasPoint.X, canvasPoint.Y]
        };

        if (ViewModel.IsWaitingForNodeInput) {
            ViewModel.ClearTransientAnnotation();
            ViewModel.InsertNodeAt(mathPoint);
            return;
        }

        if (ViewModel.IsWaitingForLineInput) {
            ViewModel.ClearTransientAnnotation();
            ViewModel.InsertLineAt(mathPoint);
            return;
        }

        if (ViewModel.IsWaitingForRectangleInput) {
            ViewModel.ClearTransientAnnotation();
            ViewModel.InsertRectangleAt(mathPoint);
        }
    }

    /// <summary>
    /// Updates the application's theme variant based on the selected Theme menu item.
    /// </summary>
    /// <param name="sender">The clicked theme menu item.</param>
    /// <param name="e">Click event arguments.</param>
    private void ThemeMenuItem_Click(object? sender, RoutedEventArgs e) {
        if (Application.Current is null || sender is not MenuItem item) {
            return;
        }

        ThemeVariant selected = item.Tag switch {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };

        Application.Current.RequestedThemeVariant = selected;
    }

    /// <summary>
    /// Closes the main window and exits the application.
    /// </summary>
    /// <param name="sender">The Quit menu item.</param>
    /// <param name="e">Click event arguments.</param>
    private void Exit_Click(object? sender, RoutedEventArgs e) {
        Close();
    }
}
