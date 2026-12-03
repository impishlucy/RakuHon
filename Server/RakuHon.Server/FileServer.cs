namespace RakuHon.Server;

public static class FileServer
{
    public static string MangaPath { get; private set; } = string.Empty;
    
    public static void Initialize()
    {
        MangaPath = Environment.GetEnvironmentVariable("MANGA_PATH") ?? String.Empty;
        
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
}