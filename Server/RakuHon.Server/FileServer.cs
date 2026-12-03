namespace RakuHon.Server;

public static class FileServer
{
    public static string MangaPath { get; private set; } = string.Empty;
    
    public static void Initialize(IConfiguration configuration)
    {
        MangaPath = configuration["FileServer:MangaPath"] 
                    ?? throw new InvalidOperationException("FileServer:MangaPath not configured");
        
        if (!Directory.Exists(MangaPath))
        {
            throw new DirectoryNotFoundException($"Manga directory not found: {MangaPath}");
        }
        
        Console.WriteLine($"FileServer initialized with path: {MangaPath}");
    }
    
    public static string GetMangaDirectory(string mangaName)
    {
        return Path.Combine(MangaPath, mangaName);
    }
    
    public static string GetChapterPath(string mangaName, int chapter)
    {
        var mangaDir = GetMangaDirectory(mangaName);
        return Directory.GetFiles(mangaDir, $"*_{chapter:D3}.cbz").FirstOrDefault() 
               ?? throw new FileNotFoundException($"Chapter {chapter} not found for {mangaName}");
    }
}