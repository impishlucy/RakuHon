using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace RakuHon;

/// <summary>
/// Provides a factory method to create memory-managed SkiaSharp image views that automatically clean up resources when unloaded.
/// </summary>
public static class ImageLoader
{
    /// <summary>
    /// Tracks active bitmaps associated with their respective canvas views to ensure proper memory cleanup without preventing garbage collection of the views.
    /// </summary>
    private static readonly ConditionalWeakTable<SKCanvasView, BitmapHolder> _activeBitmaps = new();

    /// <summary>
    /// Holds the state and image data for a specific SKCanvasView instance.
    /// </summary>
    private class BitmapHolder
    {
        /// <summary>
        /// The loaded SkiaSharp bitmap currently in memory.
        /// </summary>
        public SKBitmap? Bitmap;

        /// <summary>
        /// The file path currently being loaded or displayed, used to discard stale asynchronous loads.
        /// </summary>
        public string? CurrentPath;
    }

    /// <summary>
    /// Creates an <see cref="SKCanvasView"/>, asynchronously loads the specified image file, and wires up lifecycle events 
    /// to automatically dispose of the image memory when the view is unloaded or replaced.
    /// </summary>
    /// <param name="path">The absolute path to the image file.</param>
    /// <returns>An initialized and memory-managed <see cref="SKCanvasView"/> displaying the loaded image.</returns>
    public static async Task<SKCanvasView> CreateView(string path)
    {
        var view = new SKCanvasView();
        await AttachTo(view, path);
        return view;
    }

    /// <summary>
    /// Attaches the image loading and lifecycle management logic to the specified canvas view, overriding any previous attachments.
    /// </summary>
    /// <param name="view">The target canvas view to attach the image to.</param>
    /// <param name="path">The absolute path to the image file.</param>
    private static async Task AttachTo(SKCanvasView view, string path)
    {
        Detach(view);
        
        var holder = new BitmapHolder { CurrentPath = path };
        _activeBitmaps.AddOrUpdate(view, holder);

        view.PaintSurface -= OnPaintSurface;
        view.PaintSurface += OnPaintSurface;

        view.Unloaded -= OnViewUnloaded;
        view.Unloaded += OnViewUnloaded;

        view.HandlerChanged -= OnHandlerChanged;
        view.HandlerChanged += OnHandlerChanged;

        await LoadAndSetAsync(view, path);
    }

    /// <summary>
    /// Detaches lifecycle events and safely disposes of the bitmap associated with the specified canvas view.
    /// </summary>
    /// <param name="view">The canvas view to clean up.</param>
    private static void Detach(SKCanvasView view)
    {
        if (_activeBitmaps.TryGetValue(view, out var holder))
        {
            holder.Bitmap?.Dispose();
            holder.Bitmap = null;
            _activeBitmaps.Remove(view);
        }
        
        view.PaintSurface -= OnPaintSurface;
        view.Unloaded -= OnViewUnloaded;
        view.HandlerChanged -= OnHandlerChanged;
    }

    /// <summary>
    /// Asynchronously decodes and resizes an image file from disk on a background thread.
    /// Scales the image down to the device's screen dimensions based on its aspect ratio if it exceeds them.
    /// </summary>
    /// <param name="path">The absolute path to the image file.</param>
    /// <returns>A task representing the asynchronous operation, containing the decoded SKBitmap or null if it failed.</returns>
    private static async Task<SKBitmap?> LoadImageAsync(string path)
    {
        // DeviceDisplay returns double, cast to int for SKImageInfo
        var screenWidth = (int)DeviceDisplay.MainDisplayInfo.Width;
        var screenHeight = (int)DeviceDisplay.MainDisplayInfo.Height;
        
        var bitmap = await Task.Run(() =>
        {
            using var stream = File.OpenRead(path);
            var original = SKBitmap.Decode(stream);
            if (original == null) return null;
            

            var aspect = (float)original.Width / original.Height;
            int targetWidth = original.Width;
            int targetHeight = original.Height;

            if (aspect >= 1)
            {
                // Landscape or square: scale by width if it exceeds screen width
                if (original.Width > screenWidth)
                {
                    targetWidth = screenWidth;
                    targetHeight = (int)(screenWidth / aspect);
                }
            }
            else
            {
                // Portrait: scale by height if it exceeds screen height
                if (original.Height > screenHeight)
                {
                    targetHeight = screenHeight;
                    targetWidth = (int)(screenHeight * aspect);
                }
            }

            if (targetWidth != original.Width || targetHeight != original.Height)
            {
                var resized = original.Resize(new SKImageInfo(targetWidth, targetHeight), SKSamplingOptions.Default);
                original.Dispose();
                return resized;
            }

            return original;
        });

        return bitmap;
    }

    /// <summary>
    /// Loads the image asynchronously and updates the canvas view, ensuring stale loads are discarded if the view requested a different image in the meantime.
    /// </summary>
    /// <param name="view">The target canvas view.</param>
    /// <param name="path">The absolute path to the image file.</param>
    private static async Task LoadAndSetAsync(SKCanvasView view, string path)
    {
        var bitmap = await LoadImageAsync(path);

        if (bitmap is null)
        {
            Log.Error($"Failed to load image at path: {path}");
            return;
        }
        
        if (_activeBitmaps.TryGetValue(view, out var holder) && holder.CurrentPath == path)
        {
            holder.Bitmap?.Dispose(); 
            holder.Bitmap = bitmap;
            view.InvalidateSurface();
        }
        else
        {
            bitmap?.Dispose(); 
        }
    }

    /// <summary>
    /// Handles the canvas paint event, applying corner clipping, drawing the loaded bitmap with aspect-fill scaling, and optional greyscale color filtering.
    /// </summary>
    /// <param name="sender">The canvas view triggering the paint event.</param>
    /// <param name="e">The paint surface event arguments containing the canvas and dimensions.</param>
    private static void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        if (sender is SKCanvasView view && _activeBitmaps.TryGetValue(view, out var holder) && holder.Bitmap != null)
        {
            var destRect = e.Info.Rect;
            if (destRect.Width <= 0 || destRect.Height <= 0) return;

            e.Surface.Canvas.Clear();
            
            bool isGreyscale = SettingsService.Theme == AppTheme.Light;
            int cornerRadius = SettingsService.Theme == AppTheme.Dark ? 24 : 0;

            // Apply internal SkiaSharp clipping for reliable rounded corners
            if (cornerRadius > 0)
            {
                using var roundRect = new SKRoundRect(destRect, cornerRadius, cornerRadius);
                e.Surface.Canvas.ClipRoundRect(roundRect, SKClipOperation.Intersect, true);
            }

            using var paint = new SKPaint();
            if (isGreyscale)
            {
                paint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                {
                    0.2126f, 0.7152f, 0.0722f, 0, 0,
                    0.2126f, 0.7152f, 0.0722f, 0, 0,
                    0.2126f, 0.7152f, 0.0722f, 0, 0,
                    0, 0, 0, 1, 0
                });
            }

            var srcRect = new SKRect(0, 0, holder.Bitmap.Width, holder.Bitmap.Height);
            
            var scale = Math.Max(destRect.Width / srcRect.Width, destRect.Height / srcRect.Height);
            var scaledWidth = srcRect.Width * scale;
            var scaledHeight = srcRect.Height * scale;
            var x = destRect.MidX - (scaledWidth / 2);
            var y = destRect.MidY - (scaledHeight / 2);
            
            var drawRect = new SKRect(x, y, x + scaledWidth, y + scaledHeight);
            
            // Use the modern overload with SKSamplingOptions
            e.Surface.Canvas.DrawBitmap(holder.Bitmap, drawRect, SKSamplingOptions.Default, paint);
        }
    }

    /// <summary>
    /// Event handler triggered when the canvas view is unloaded from the visual tree, triggering memory cleanup.
    /// </summary>
    /// <param name="sender">The canvas view being unloaded.</param>
    /// <param name="e">Standard event arguments.</param>
    private static void OnViewUnloaded(object? sender, EventArgs e)
    {
        if (sender is SKCanvasView view) Detach(view);
    }

    /// <summary>
    /// Event handler triggered when the view's handler changes, ensuring cleanup if the native handler is destroyed or detached.
    /// </summary>
    /// <param name="sender">The canvas view whose handler changed.</param>
    /// <param name="e">Standard event arguments.</param>
    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is SKCanvasView view && view.Handler == null) Detach(view);
    }
}