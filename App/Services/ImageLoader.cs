using System.IO;
using System.Threading.Tasks;
using SkiaSharp;

namespace RakuHon;

/// <summary>
/// Provides utility methods for asynchronously loading image files as SkiaSharp bitmaps, with optional width-based resizing.
/// </summary>
public static class ImageLoader
{
    /// <summary>
    /// Asynchronously loads an image file from the specified path as a SkiaSharp bitmap, optionally resizing it to a maximum width while preserving aspect ratio.
    /// </summary>
    /// <param name="path">The path to the image file to load.</param>
    /// <param name="maxWidth">The optional maximum width for the loaded image. If specified and the original image is wider, the image is resized proportionally.</param>
    /// <returns>A task that represents the asynchronous load operation. The task result contains the loaded bitmap, or null if the image could not be decoded or resized.</returns>
    public static async Task<SKBitmap?> LoadImageAsync(string path, int? maxWidth = null)
    {

        var bitmap = await Task.Run(() =>
        {
            using var stream = File.OpenRead(path);
            var original = SKBitmap.Decode(stream);

            if (maxWidth.HasValue && original.Width > maxWidth.Value)
            {
                var scale = (float)maxWidth.Value / original.Width;
                var newWidth = (int)(original.Width * scale);
                var newHeight = (int)(original.Height * scale);

                var resized = original.Resize(new SKImageInfo(newWidth, newHeight), SKSamplingOptions.Default);
                original.Dispose();
                return resized;
            }

            return original;
        });

        return bitmap;
    }
}