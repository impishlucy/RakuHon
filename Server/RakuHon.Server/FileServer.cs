namespace RakuHon.Server;

public static class FileServer
{
    public static void Initialize()
    {
        Globals.MangaPath = Environment.GetEnvironmentVariable("MANGA_PATH") ?? String.Empty;
        
        if (!Directory.Exists(Globals.MangaPath))
        {
            throw new DirectoryNotFoundException($"[FileServer] Manga directory not found: {Globals.MangaPath}");
        }
        
        Console.WriteLine($"[FileServer] FileServer initialized with path: {Globals.MangaPath}");
    }
}