using System.Globalization;

namespace RakuHon;

/// <summary>
/// Provides centralized file-system storage operations for manga content, including path resolution, chapter download persistence, cache validation, and cleanup.
/// </summary>
public static class Storage
{
    private static string MangaDirectory => Path.Combine(FileSystem.AppDataDirectory, "manga");
    private static string MangaPreviewDirectory => Path.Combine(FileSystem.AppDataDirectory, "previews");
    private static string MangaBannerDirectory => Path.Combine(FileSystem.AppDataDirectory, "banners");
    private static string MangaReadingDirectory => Path.Combine(FileSystem.AppDataDirectory, "reading");
    
    
    static Storage()
    {
        if (!Directory.Exists(MangaDirectory)) Directory.CreateDirectory(MangaDirectory);
        if (!Directory.Exists(MangaPreviewDirectory)) Directory.CreateDirectory(MangaPreviewDirectory);
        if (!Directory.Exists(MangaBannerDirectory)) Directory.CreateDirectory(MangaBannerDirectory);
        if (!Directory.Exists(MangaReadingDirectory)) Directory.CreateDirectory(MangaReadingDirectory);
    }

    /// <summary>
    /// Gets the directory path used to store files for the specified manga.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <return>The full path to the manga storage directory.</return>
    private static string GetMangaPath(int mangaId)
    {
        return Path.Combine(MangaDirectory, mangaId.ToString());
    }

    /// <summary>
    /// Gets the full file path for the CBZ archive of the specified manga chapter in the application's manga storage directory.
    /// </summary>
    /// <param name="mangaId">The identifier of the manga.</param>
    /// <param name="chapter">The chapter number.</param>
    /// <return>The full path to the chapter CBZ file.</return>
    private static string GetMangaFilePath(int mangaId, float chapter)
    {
        return Path.Combine(MangaDirectory, mangaId.ToString(), $"chapter_{chapter}.cbz");
    }

    /// <summary>
    /// Gets the cache directory path used for reading the specified manga chapter.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="chapter">The chapter number.</param>
    /// <return>The full path to the cached manga chapter reading directory.</return>
    private static string GetMangaReadingPath(int mangaId)
    {
        
        return Path.Combine(MangaReadingDirectory, mangaId.ToString());
    }

    /// <summary>
    /// Gets the directory path used to store cached manga preview files.
    /// </summary>
    /// <return>The full path to the manga preview cache directory.</return>
    public static string GetMangaPreviewPath(int mangaId)
    {
        return Path.Combine(MangaPreviewDirectory, mangaId.ToString());
    }
    
    /// <summary>
    /// Gets the directory path used to store cached manga banner files.
    /// </summary>
    /// <return>The full path to the manga banner cache directory.</return>
    private static string GetMangaBannerPath(int mangaId)
    {
        return Path.Combine(MangaBannerDirectory, mangaId.ToString());
    }

    /// <summary>
    /// Extracts the chapter number from a chapter file path.
    /// </summary>
    /// <param name="path">The path to the chapter file.</param>
    /// <return>The parsed chapter number, or -1 if the file name does not use the expected chapter naming format.</return>
    private static int GetChapterNumberFromPath(string path)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        if (fileName.StartsWith("chapter_")) return int.Parse(fileName.Substring("chapter_".Length));

        return -1;
    }

    /// <summary>
    /// Gets the stored manga file entries available for the specified manga.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <return>A task that resolves to the list of available stored manga files.</return>
    public static async Task<List<MangaFile>> GetAvailableFiles(int mangaId)
    {
        var db = await Database.GetConnectionAsync();
        
        var files = await db.Table<MangaFile>().Where(x => x.MangaId == mangaId).ToListAsync();
        await db.CloseAsync();
        
        return files;
    }

    /// <summary>
    /// Downloads the specified manga chapter if it is not already available locally, stores it in the chapter cache, and records its file path in the database.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="chapter">The chapter number to download.</param>
    /// <return>The local file path of the downloaded or existing chapter file, or null if the download fails.</return>
    public static async Task<string?> TryGetChapterAsync(int mangaId, int chapter)
    {
        var finalPath = GetMangaFilePath(mangaId, chapter);
        var db = await Database.GetConnectionAsync();
        bool fileRedownload = false;
        
        var checkManga = await db.Table<MangaFile>()
            .Where(f => f.MangaId == mangaId && Math.Abs(f.ChapterNumber - chapter) < 0.000001)
            .FirstOrDefaultAsync();
        
        if (checkManga != null && !string.IsNullOrEmpty(checkManga.FilePath))
        {
            // Already exists and does not need to be downloaded again.
            if (File.Exists(checkManga.FilePath)) return checkManga.FilePath;
            
            // File exists in DB but not on disk, redownload.
            finalPath = checkManga.FilePath;
            fileRedownload = true;
        }
        
        var downloadedPath = await ApiClient.DownloadChapterAsync(mangaId, chapter);
        if (string.IsNullOrEmpty(downloadedPath)) return null;
        
        File.Move(downloadedPath, finalPath, overwrite: true);

        if (!fileRedownload)
        {
            if (checkManga != null)
            {
                checkManga.LastModified = DateTime.UtcNow;
                checkManga.FilePath = finalPath;
                await db.UpdateAsync(checkManga);
                await db.CloseAsync();
                return finalPath;
            }
            
            var mangaFile = new MangaFile
            {
                MangaId = mangaId,
                ChapterNumber = chapter,
                FilePath = finalPath,
                LastModified = DateTime.UtcNow
            };
        
            await db.InsertOrReplaceAsync(mangaFile);
            await db.CloseAsync();
        }
        
        return finalPath;
    }
    
    /// <summary>
    /// Downloads the specified manga chapter if it is not already available locally, stores it in the chapter cache, and records its file path in the database.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="downloadUrl">The chapter number to download.</param>
    /// <return>The local file path of the downloaded or existing chapter file, or null if the download fails.</return>
    public static async Task<string> TryGetMangaPreview(int mangaId, string downloadUrl)
    {
        string path = GetMangaPreviewPath(mangaId);
        string imagePath = path + mangaId + ".jpg";

        // Try get cached image.
        if (File.Exists(imagePath)) return imagePath;
        
        // Download actual image from Anilist.
        try
        {
            Log.Info($"[MangaPreviewLoader] Start getting manga preview for {mangaId}");
            HttpClient _http = new HttpClient
            {
                BaseAddress = new Uri(downloadUrl),
                Timeout = TimeSpan.FromSeconds(5)
            };
            
            var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            var result = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            
            result.EnsureSuccessStatusCode();
            
            Log.Info($"[MangaPreviewLoader] Downloaded manga preview for {mangaId}");

            // Every endpoint now answers with an ApiResult<T> envelope, success or failure.
            var raw = await result.Content.ReadAsByteArrayAsync();
            
            // Save image to storage
            await File.WriteAllBytesAsync(imagePath, raw);
            
            return File.Exists(imagePath) ? imagePath : "";
        }
        catch (Exception ex)
        {
            Log.Error("[MangaPreviewLoader]: " + ex.Message);
            return "";
        }
    }
        
    /// <summary>
    /// Downloads the specified manga chapter if it is not already available locally, stores it in the chapter cache, and records its file path in the database.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="downloadUrl">The chapter number to download.</param>
    /// <return>The local file path of the downloaded or existing chapter file, or null if the download fails.</return>
    public static async Task<string> TryGetMangaBanner(int mangaId, string downloadUrl)
    {
        string path = GetMangaBannerPath(mangaId);
        string imagePath = path + mangaId + ".jpg";

        // Try get cached image.
        if (File.Exists(imagePath)) return imagePath;
        
        // Download actual image from Anilist.
        try
        {
            Log.Info($"[MangaPreviewLoader] Start getting manga banner for {mangaId}");
            HttpClient _http = new HttpClient
            {
                BaseAddress = new Uri(downloadUrl),
                Timeout = TimeSpan.FromSeconds(5)
            };
            
            var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            var result = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            
            result.EnsureSuccessStatusCode();
            
            Log.Info($"[MangaPreviewLoader] Downloaded manga banner for {mangaId}");

            // Every endpoint now answers with an ApiResult<T> envelope, success or failure.
            var raw = await result.Content.ReadAsByteArrayAsync();
            
            // Save image to storage
            await File.WriteAllBytesAsync(imagePath, raw);
            
            return File.Exists(imagePath) ? imagePath : "";
        }
        catch (Exception ex)
        {
            Log.Error("[MangaPreviewLoader]: " + ex.Message);
            return "";
        }
    }

    /// <summary>
    /// Deletes all locally stored manga files and cached application data.
    /// </summary>
    /// <remarks>
    /// This operation recursively removes the manga storage directory and cache directory when manga storage exists.
    /// </remarks>
    public static void ClearAllFilesAsync()
    {
        // Nuclear Option, when user Logs out.
        if (Directory.Exists(MangaDirectory))
        {
            Directory.Delete(MangaDirectory, recursive: true);
            Directory.Delete(FileSystem.CacheDirectory, recursive: true);
        }
    }

    /// <summary>
    /// Synchronizes the cached chapter files for the specified manga with the database and removes chapters beyond the configured cache size.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga whose chapter cache should be synchronized.</param>
    /// <param name="reverse">A value indicating whether chapters should be evaluated in descending chapter order.</param>
    /// <return>A task that represents the asynchronous cache synchronization operation.</return>
    private static async Task KeepChapterCacheInSync(int mangaId, bool reverse = false)
    {
        Restart:
        var chaptersToKeep = SettingsService.ChapterSize;
        
        var chaptersOnDisk = Directory.GetFiles(GetMangaPath(mangaId), "*.cbz", SearchOption.AllDirectories).ToList();
        
        if (chaptersOnDisk.Count == 0) return;
        
        if (chaptersOnDisk.Count <= chaptersToKeep) return;

        if (reverse) chaptersOnDisk.Reverse();
        
        var db = await Database.GetConnectionAsync();
        
        // Delete what is out of ChapterSize limits.
        foreach (var s in chaptersOnDisk.ToList())
        {
            if (chaptersOnDisk.Count <= chaptersToKeep) break;
            
            var chapter = GetChapterNumberFromPath(s);
        
            File.Delete(s);

            var dbFile = await db.Table<MangaFile>().Where(f => f.MangaId == mangaId && Math.Abs(f.ChapterNumber - chapter) < 0.001)
                .FirstOrDefaultAsync();
            
            dbFile.FilePath = string.Empty;

            await db.UpdateAsync(dbFile);

            chaptersOnDisk.Remove(s);
        }
        
        await db.CloseAsync();
    }
}