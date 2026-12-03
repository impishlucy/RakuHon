namespace RakuHon;

public static class Storage
{
    public static string MangaDirectory => Path.Combine(FileSystem.AppDataDirectory, "manga");
    public static string CacheDirectory => FileSystem.CacheDirectory;
    
    static Storage()
    {
        if (!Directory.Exists(MangaDirectory))
        {
            Directory.CreateDirectory(MangaDirectory);
        }
    }
    
    public static string GetMangaPath(int mangaId, int chapter)
    {
        return Path.Combine(MangaDirectory, $"manga_{mangaId}_chapter_{chapter}.cbz");
    }
    
    public static string GetExtractedPath(int mangaId, int chapter)
    {
        return Path.Combine(MangaDirectory, $"manga_{mangaId}_chapter_{chapter}");
    }
    
    public static bool HasChapter(int mangaId, int chapter)
    {
        var cbzPath = GetMangaPath(mangaId, chapter);
        var extractedPath = GetExtractedPath(mangaId, chapter);
        
        return File.Exists(cbzPath) || Directory.Exists(extractedPath);
    }
    
    public static async Task<string> DownloadChapterAsync(ApiClient apiClient, int mangaId, int chapter, IProgress<double>? progress = null)
    {
        var localPath = GetMangaPath(mangaId, chapter);
        
        if (File.Exists(localPath))
        {
            return localPath;
        }
        
        var downloadedPath = await apiClient.DownloadChapterAsync(mangaId, chapter, progress);
        if (downloadedPath == null)
        {
            throw new Exception("Failed to download chapter");
        }
        
        File.Move(downloadedPath, localPath, overwrite: true);
        
        var fileInfo = new FileInfo(localPath);
        var mangaFile = new MangaFile
        {
            MangaId = mangaId,
            ChapterNumber = chapter,
            LocalPath = localPath,
            FileSizeBytes = fileInfo.Length,
            DownloadedAt = DateTime.UtcNow
        };
        
        var db = await Database.GetConnectionAsync();
        await db.InsertOrReplaceAsync(mangaFile);
        
        return localPath;
    }
    
    public static async Task<string[]> GetChapterPagesAsync(int mangaId, int chapter)
    {
        var extractedPath = GetExtractedPath(mangaId, chapter);
        
        if (!Directory.Exists(extractedPath))
        {
            var cbzPath = GetMangaPath(mangaId, chapter);
            if (!File.Exists(cbzPath))
            {
                throw new FileNotFoundException("Chapter not found");
            }
            
            await CbzExtractor.ExtractAsync(cbzPath, extractedPath);
        }
        
        var imageFiles = Directory.GetFiles(extractedPath, "*.*")
            .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                       f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                       f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => ExtractPageNumber(f))
            .ToArray();
        
        return imageFiles;
    }
    
    private static int ExtractPageNumber(string filePath)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var match = System.Text.RegularExpressions.Regex.Match(fileName, @"\d+");
        
        if (match.Success)
        {
            return int.Parse(match.Value);
        }
        
        return 0;
    }
    
    public static async Task<long> GetCacheSizeAsync()
    {
        var size = 0L;
        
        if (Directory.Exists(MangaDirectory))
        {
            foreach (var file in Directory.GetFiles(MangaDirectory, "*", SearchOption.AllDirectories))
            {
                size += new FileInfo(file).Length;
            }
        }
        
        return size;
    }
    
    public static async Task ClearCacheAsync(bool keepDownloaded = true)
    {
        if (Directory.Exists(MangaDirectory))
        {
            foreach (var directory in Directory.GetDirectories(MangaDirectory))
            {
                if (!directory.EndsWith(".cbz"))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            
            if (!keepDownloaded)
            {
                foreach (var file in Directory.GetFiles(MangaDirectory, "*.cbz"))
                {
                    File.Delete(file);
                }
                
                var db = await Database.GetConnectionAsync();
                await db.DeleteAllAsync<MangaFile>();
            }
        }
    }
    
    public static async Task DeleteChapterAsync(int mangaId, int chapter)
    {
        var cbzPath = GetMangaPath(mangaId, chapter);
        var extractedPath = GetExtractedPath(mangaId, chapter);
        
        if (File.Exists(cbzPath))
        {
            File.Delete(cbzPath);
        }
        
        if (Directory.Exists(extractedPath))
        {
            Directory.Delete(extractedPath, recursive: true);
        }
        
        var db = await Database.GetConnectionAsync();
        var file = await db.Table<MangaFile>()
            .Where(f => f.MangaId == mangaId && f.ChapterNumber == chapter)
            .FirstOrDefaultAsync();
        
        if (file != null)
        {
            await db.DeleteAsync(file);
        }
    }
}