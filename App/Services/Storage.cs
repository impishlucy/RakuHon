namespace RakuHon;

/// <summary>
/// Provides centralized file-system storage operations for manga content, including path resolution, chapter download persistence, cache validation, and cleanup.
/// </summary>
public static class Storage
{
    private static string MangaDirectory => Path.Combine(FileSystem.AppDataDirectory, "manga");
    private static string MangaPreviewDirectory => Path.Combine(FileSystem.AppDataDirectory, "previews");
    private static string MangaBannerDirectory => Path.Combine(FileSystem.AppDataDirectory, "banners");
    
    
    static Storage()
    {
        if (!Directory.Exists(MangaDirectory)) Directory.CreateDirectory(MangaDirectory);
        if (!Directory.Exists(MangaPreviewDirectory)) Directory.CreateDirectory(MangaPreviewDirectory);
        if (!Directory.Exists(MangaBannerDirectory)) Directory.CreateDirectory(MangaBannerDirectory);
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
    private static string GetMangaReadingPath(int mangaId, float chapter)
    {
        return Path.Combine(FileSystem.CacheDirectory, mangaId.ToString(), chapter.ToString());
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
    /// Determines whether a downloaded file exists for the specified manga chapter.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="chapter">The chapter number to check.</param>
    /// <return>A task that resolves to true if the chapter file exists; otherwise, false.</return>
    public static async Task<bool> HasChapter(int mangaId, int chapter)
    {
        var db = await Database.GetConnectionAsync();
        
        var file = await db.Table<MangaFile>()
            .Where(x => x.MangaId == mangaId && x.ChapterNumber == chapter).FirstOrDefaultAsync();
        
        return File.Exists(file.FilePath);
    }
    

    /// <summary>
    /// Downloads the specified manga chapter if it is not already available locally, stores it in the chapter cache, and records its file path in the database.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga.</param>
    /// <param name="chapter">The chapter number to download.</param>
    /// <return>The local file path of the downloaded or existing chapter file, or null if the download fails.</return>
    public static async Task<string?> DownloadChapterAsync(int mangaId, int chapter)
    {
        var finalPath = GetMangaFilePath(mangaId, chapter);
        var db = await Database.GetConnectionAsync();
        bool fileRedownload = false;
        
        var checkManga = await db.Table<MangaFile>()
            .Where(f => f.MangaId == mangaId && f.ChapterNumber == chapter)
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
            var mangaFile = new MangaFile
            {
                MangaId = mangaId,
                ChapterNumber = chapter,
                FilePath = finalPath,
                LastModified = DateTime.UtcNow
            };
        
            await db.InsertOrReplaceAsync(mangaFile);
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
    public static async Task KeepChapterCacheInSync(int mangaId, bool reverse)
    {
        Restart:
        var chaptersToKeep = SettingsService.ChapterSize;
        
        var chaptersOnDisk = Directory.GetFiles(GetMangaPath(mangaId), "*.cbz", SearchOption.AllDirectories);
        
        var db = await Database.GetConnectionAsync();
        
        List<MangaFile> checkManga;

        if (reverse)
        {
            checkManga = await db.Table<MangaFile>()
                .Where(f => f.MangaId == mangaId)
                .OrderByDescending(f => f.ChapterNumber)
                .ToListAsync();
        }
        else
        {
            checkManga = await db.Table<MangaFile>()
                .Where(f => f.MangaId == mangaId)
                .OrderBy(f => f.ChapterNumber)
                .ToListAsync();
        }
        
        // Edgecases
        if (checkManga == null || checkManga.Count == 0)
        {
            if (chaptersOnDisk.Length == 0) return; // Does not exist at all.
            
            // Manga does not exist in DB, but on disk. Need to readd them into the DB first, then continue normally.
            await RefreshDBFiles(mangaId);
            goto Restart;
        }
        
        // Check if manga and disk have the same amount of chapters.
        if (chaptersOnDisk.Length != checkManga.Count)
        {
            // No they don't, so we need to refresh the DB files.
            await RefreshDBFiles(mangaId);
            goto Restart;
        }
        
        // Check if manga has more chapters than we want to keep.
        if (checkManga.Count <= chaptersToKeep) return;
        
        // Delete what is out of ChapterSize limits.
        while (checkManga.Count > chaptersToKeep)
        {
            var chapter = checkManga.First();
            string cbzPath;

            cbzPath = !string.IsNullOrEmpty(chapter.FilePath) ? chapter.FilePath : GetMangaFilePath(mangaId, chapter.ChapterNumber);
        
            var extractedPath = GetMangaReadingPath(mangaId, chapter.ChapterNumber);
        
            if (File.Exists(cbzPath)) File.Delete(cbzPath);

            if (Directory.Exists(extractedPath)) Directory.Delete(extractedPath, recursive: true);
            
            await db.DeleteAsync(chapter);
            checkManga.Remove(chapter);
        }
    }

    /// <summary>
    /// Rebuilds the database records for downloaded chapter files of the specified manga based on the files currently stored on disk.
    /// </summary>
    /// <param name="mangaId">The unique identifier of the manga whose stored chapter file records should be refreshed.</param>
    /// <return>A task that represents the asynchronous refresh operation.</return>
    private static async Task RefreshDBFiles(int mangaId)
    {
        var db = await Database.GetConnectionAsync();
        
        // Nuke the DB for this manga
        await db.Table<MangaFile>().Where(f => f.MangaId == mangaId).DeleteAsync();
        
        var chaptersOnDisk = Directory.GetFiles(GetMangaPath(mangaId), "*.cbz", SearchOption.AllDirectories);

        foreach (var item in chaptersOnDisk)
        {
            var chapter = GetChapterNumberFromPath(item);
            
            if (chapter != -1)
            {
                await db.InsertAsync(new MangaFile
                {
                    MangaId = mangaId,
                    ChapterNumber = chapter,
                    FilePath = item,
                    LastModified = DateTime.Now
                });
            }
            else
            {
                // Remove broken file from disk
                File.Delete(item);
            }
        }
    } 
}