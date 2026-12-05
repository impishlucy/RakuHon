using System.Collections.Concurrent;

namespace RakuHon.Server;

public static class FileWatcher
{
    private static FileSystemWatcher? _watcher;
    private static readonly ConcurrentQueue<(string Path, bool IsFolder, bool IsDelete)> _taskQueue = new();
    private static bool _isProcessorRunning;

    public static void Start()
    {
        _watcher = new FileSystemWatcher(Globals.MangaPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
        };

        // Watch for Created and Deleted events
        _watcher.Created += OnCreated;
        _watcher.Deleted += OnDeleted;

        _watcher.EnableRaisingEvents = true;
        Console.WriteLine("[FileWatcher] File watcher started");

        // Start the background processor
        if (!_isProcessorRunning)
        {
            _isProcessorRunning = true;
            _ = Task.Run(ProcessQueueAsync);
        }
    }

    private static void OnCreated(object sender, FileSystemEventArgs e)
    {
        var isDirectory = Directory.Exists(e.FullPath);
        _taskQueue.Enqueue((e.FullPath, isDirectory, false));
        
    }

    private static void OnDeleted(object sender, FileSystemEventArgs e)
    {
        var isDirectory = !e.FullPath.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase);
        _taskQueue.Enqueue((e.FullPath, isDirectory, true));
    }

    private static async Task ProcessQueueAsync()
    {
        while (true)
        {
            while (_taskQueue.IsEmpty)
            {
                await Task.Delay(500);
            }
            
            await Task.Delay(1000);

            // Drain the queue completely into tasks
            var itemsToProcess = new List<(string Path, bool IsFolder, bool IsDelete)>();
            while (_taskQueue.TryDequeue(out var item))
            {
                itemsToProcess.Add(item);
            }

            if (itemsToProcess.Count == 0) continue;

            // Sort by tasks: Folder Deletions > Folder Creations > File Deletions > File Creations
            var sortedItems = itemsToProcess
                .OrderByDescending(x => x.IsFolder && x.IsDelete)
                .ThenByDescending(x => x.IsFolder)
                .ThenByDescending(x => x.IsDelete)
                .ThenBy(x => x.Path);

            // Process tasks
            foreach (var item in sortedItems)
            {
                try
                {
                    if (Globals.IsDebug)
                        Console.WriteLine($"[FileWatcher] {(item.IsDelete ? "Deleting" : "Creating")} {(item.IsFolder ? "folder" : "file")}: {item.Path}");
                    
                    if (item.IsDelete)
                        await HandleDeletion(item.Path, item.IsFolder);
                    else
                        await HandleCreation(item.Path);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] [FileWatcher] Error processing {item.Path}: {ex.Message}");
                }
            }
        }
    }

    private static async Task HandleCreation(string path)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[FileWatcher] Handling creating of: {path}");
        
        await StorageScanner.ScanManually(path);
    }

    private static async Task HandleDeletion(string path, bool isFolder)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[FileWatcher] Handling deleting of {(isFolder ? "folder" : "file")}: {path}");

        if (isFolder)
        {
            var allManga = await Database.GetAllMangaAsync();
            var manga = allManga.FirstOrDefault(m => m.StoragePath == path);
            
            if (manga != null)
            {
                var files = await Database.GetFilesByMangaIdAsync(manga.Id);
                foreach (var file in files)
                {
                    await Database.DeleteFileAsync(file.Id);
                }
                
                if (Globals.IsDebug)
                    Console.WriteLine($"[FileWatcher] Deleted all file records for manga: {manga.Title}");
            }
        }
        else
        {
            if (!path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase)) return;

            var folder = Path.GetDirectoryName(path)!;
            var allManga = await Database.GetAllMangaAsync();
            var manga = allManga.FirstOrDefault(m => m.StoragePath == folder);

            if (manga == null) return;

            var files = await Database.GetFilesByMangaIdAsync(manga.Id);
            var file = files.FirstOrDefault(f => f.FilePath == path);

            if (file != null)
            {
                await Database.DeleteFileAsync(file.Id);
                
                if (Globals.IsDebug)
                    Console.WriteLine($"[FileWatcher] Deleted file record: {Path.GetFileName(path)}");
            }
        }
    }

    public static void Stop()
    {
        _taskQueue.Clear();
        _watcher?.Dispose();
        _watcher = null;
    }
}