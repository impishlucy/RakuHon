using SkiaSharp;

namespace RakuHon;

public static class ImageLoader
{
    private static readonly Dictionary<string, SKBitmap> _cache = new();
    private static readonly SemaphoreSlim _cacheLock = new(1, 1);
    
    public static async Task<SKBitmap?> LoadImageAsync(string path, int? maxWidth = null)
    {
        await _cacheLock.WaitAsync();
        try
        {
            var cacheKey = maxWidth.HasValue ? $"{path}_{maxWidth}" : path;
            
            if (_cache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }
            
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
            
            _cache[cacheKey] = bitmap;
            return bitmap;
        }
        finally
        {
            _cacheLock.Release();
        }
    }
    
    public static void ClearCache()
    {
        _cacheLock.Wait();
        try
        {
            foreach (var bitmap in _cache.Values)
            {
                bitmap.Dispose();
            }
            _cache.Clear();
        }
        finally
        {
            _cacheLock.Release();
        }
    }
}