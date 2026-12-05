namespace RakuHon;

public static class Storage
{
    private static string MangaDirectory => Path.Combine(FileSystem.AppDataDirectory, "manga");
    
    static Storage()
    {
        if (!Directory.Exists(MangaDirectory))
        {
            Directory.CreateDirectory(MangaDirectory);
        }
    }
    
    public static string GetMangaPath(int mangaId, int chapter)
    {
        return Path.Combine(MangaDirectory, mangaId.ToString(), $"chapter_{chapter}.cbz");
    }
    
    public static string GetMangaReadingPath(int mangaId, int chapter)
    {
        return Path.Combine(FileSystem.CacheDirectory, mangaId.ToString(), chapter.ToString());
    }
    
    public static async Task<bool> HasChapter(int mangaId, int chapter)
    {
        var db = await Database.GetConnectionAsync();
        
        var file = await db.Table<MangaFile>()
            .Where(x => x.MangaId == mangaId && x.ChapterNumber == chapter).FirstOrDefaultAsync();
        
        return File.Exists(file.FilePath);
    }
    
    public static async Task<string?> DownloadChapterAsync(int mangaId, int chapter)
    {
        var finalPath = GetMangaPath(mangaId, chapter);
        var db = await Database.GetConnectionAsync();
        bool fileRedownload = false;
        
        var checkManga = await db.Table<MangaFile>()
            .Where(f => f.MangaId == mangaId && f.ChapterNumber == chapter)
            .FirstOrDefaultAsync();
        
        if (checkManga != null && !string.IsNullOrEmpty(checkManga.FilePath))
        {
            if (File.Exists(checkManga.FilePath))
            {
                // Already exists and does not need to be downloaded again.
                return checkManga.FilePath;
            }
            
            // File exists in DB but not on disk, redownload.
            finalPath = checkManga.FilePath;
            fileRedownload = true;
        }
        
        var downloadedPath = await ApiClient.DownloadChapterAsync(mangaId, chapter);
        if (downloadedPath == null || downloadedPath.Value == null)
        {
            return null;
        }
        
        File.Move(downloadedPath.Value, finalPath, overwrite: true);

        if (!fileRedownload)
        {
            var dbFile = await db.Table<MangaFile>()
                .Where(f => f.MangaId == mangaId)
                .OrderByDescending(f => f.ChapterNumber)
                .FirstOrDefaultAsync();
            
            int lastId;
        
            lastId = dbFile?.Id ?? 0;
        
            var mangaFile = new MangaFile
            {
                Id = lastId + 1,
                MangaId = mangaId,
                ChapterNumber = chapter,
                FilePath = finalPath,
                LastModified = DateTime.UtcNow
            };
        
            await db.InsertOrReplaceAsync(mangaFile);
        }
        
        return finalPath;
    }
    
    public static void ClearDownloadsAsync()
    {
        if (Directory.Exists(MangaDirectory))
        {
            Directory.Delete(MangaDirectory, recursive: true);
            Directory.CreateDirectory(MangaDirectory);
            Directory.Delete(FileSystem.CacheDirectory, recursive: true);
            Directory.CreateDirectory(FileSystem.CacheDirectory);
        }
    }
    
    public static async Task DeleteChapterAsync(int mangaId, int chapter)
    {
        var db = await Database.GetConnectionAsync();
        
        var checkManga = await db.Table<MangaFile>()
            .Where(f => f.MangaId == mangaId && f.ChapterNumber == chapter)
            .FirstOrDefaultAsync();

        string cbzPath;

        if (checkManga != null && string.IsNullOrEmpty(checkManga.FilePath) && File.Exists(checkManga.FilePath))
        {
            cbzPath = checkManga.FilePath;
        }
        else
        {
            cbzPath = GetMangaPath(mangaId, chapter);
        }
        
        var extractedPath = GetMangaReadingPath(mangaId, chapter);
        
        if (File.Exists(cbzPath))
        {
            File.Delete(cbzPath);
        }
        
        if (Directory.Exists(extractedPath))
        {
            Directory.Delete(extractedPath, recursive: true);
        }

        if (checkManga == null)
        {
            checkManga = await db.Table<MangaFile>()
                .Where(f => f.MangaId == mangaId && f.ChapterNumber == chapter)
                .FirstOrDefaultAsync();
        }
        
        if (checkManga != null)
        {
            await db.DeleteAsync(checkManga);
        }
    }
}