using System.Text.RegularExpressions;
using Kavita.AniListNet;

namespace RakuHon.Server;

public static class FileWatcher
{
    private static FileSystemWatcher? _watcher;
    private static AniClient? _anilistClient;
    private static readonly Regex ChapterRegex = new(@"_(\d+)\.cbz$", RegexOptions.Compiled);
    
    public static void Start(AniClient anilistClient)
    {
        _anilistClient = anilistClient;
        
        _watcher = new FileSystemWatcher(FileServer.MangaPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
        };
        
        _watcher.Created += async (s, e) => await OnFileChanged(e.FullPath);
        _watcher.Changed += async (s, e) => await OnFileChanged(e.FullPath);
        _watcher.Deleted += async (s, e) => await OnFileDeleted(e.FullPath);
        
        _watcher.EnableRaisingEvents = true;
        Console.WriteLine("File watcher started");
    }
    
    private static async Task OnFileChanged(string filePath)
    {
        if (!filePath.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
            return;
        
        var folder = Path.GetDirectoryName(filePath)!;
        var mangaName = Path.GetFileName(folder);
        
        // Debounce to avoid multiple scans for rapid changes
        await Task.Delay(1000);
        await StorageScanner.ScanAsync(_anilistClient!);
    }
    
    private static async Task OnFileDeleted(string filePath)
    {
        if (!filePath.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
            return;
        
        var folder = Path.GetDirectoryName(filePath)!;
        var allManga = await Database.GetAllMangaAsync();
        var manga = allManga.FirstOrDefault(m => m.StoragePath == folder);
        
        if (manga == null)
            return;
        
        var match = ChapterRegex.Match(filePath);
        if (!match.Success)
            return;
        
        var chapterNumber = int.Parse(match.Groups[1].Value);
        var files = await Database.GetFilesByMangaIdAsync(manga.Id);
        var file = files.FirstOrDefault(f => f.ChapterNumber == chapterNumber);
        
        if (file != null)
        {
            await Database.DeleteFileAsync(file.Id);
            Console.WriteLine($"Deleted file record for {manga.Title} chapter {chapterNumber}");
        }
    }
    
    public static void Stop()
    {
        _watcher?.Dispose();
        _watcher = null;
    }
}