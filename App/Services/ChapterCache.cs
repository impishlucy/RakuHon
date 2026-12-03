namespace RakuHon;

public static class ChapterCache
{
    private const long MaxCacheSizeBytes = 2L * 1024 * 1024 * 1024; // 2 GB
    
    public static async Task EnforceCacheLimitAsync()
    {
        var currentSize = await Storage.GetCacheSizeAsync();
        
        if (currentSize <= MaxCacheSizeBytes)
        {
            return;
        }
        
        var db = await Database.GetConnectionAsync();
        var files = await db.Table<MangaFile>()
            .OrderBy(f => f.LastModified)
            .ToListAsync();
        
        foreach (var file in files)
        {
            if (currentSize <= MaxCacheSizeBytes)
            {
                break;
            }
            
            await Storage.DeleteChapterAsync(file.MangaId, file.ChapterNumber);
            currentSize -= file.FileSizeBytes;
        }
    }
}