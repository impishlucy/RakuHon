namespace RakuHon.Server;

/// <summary>
/// Provides startup initialization for the server's file storage location.
/// </summary>
public static class FileServer
{
    /// <summary>
    /// Initializes the file server's manga storage path from the MANGA_PATH environment variable and verifies that the directory exists.
    /// </summary>
    /// <return>
    /// true if the configured manga directory exists; otherwise, false.
    /// </return>
    public static bool Initialize()
    {
        Globals.MangaPath = Environment.GetEnvironmentVariable("MANGA_PATH") ?? String.Empty;
        
        if (!Directory.Exists(Globals.MangaPath))
        {
            Console.WriteLine($"[FileServer] Manga directory not found: {Globals.MangaPath}");
            return false;
        }
        
        Console.WriteLine($"[FileServer] FileServer initialized with path: {Globals.MangaPath}");
        return true;
    }
}