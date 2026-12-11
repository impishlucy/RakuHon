using System.Collections.Concurrent;

namespace RakuHon.Server;

public static class FileWatcher
{
    private static FileSystemWatcher? _watcher;
    private static readonly ConcurrentQueue<(string Path, bool IsFolder, bool IsDelete)> _taskQueue = new();
    private static bool _isProcessorRunning;

    // In-memory cache to strictly ignore paths we've already handled
    private static readonly ConcurrentDictionary<string, DateTime> _processedPaths = new();

    public static void Start()
    {
        try
        {
            _watcher = new FileSystemWatcher(Globals.MangaPath)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
            };

            _watcher.Created += OnCreated;
            _watcher.Deleted += OnDeleted;

            _watcher.EnableRaisingEvents = true;
            Console.WriteLine("[FileWatcher] File watcher started");

            if (!_isProcessorRunning)
            {
                _isProcessorRunning = true;
                _ = Task.Run(ProcessQueueAsync);
            }
        } 
        catch (Exception ex)
        {
            Console.WriteLine($"[Error] [FileWatcher] Exception in file watcher: {ex.Message}");
        }
    }

    private static void OnCreated(object sender, FileSystemEventArgs e)
    {
        // If we already processed this path, ignore the OS duplicate event
        if (_processedPaths.ContainsKey(e.FullPath)) return;
        
        var isDirectory = Directory.Exists(e.FullPath);
        _taskQueue.Enqueue((e.FullPath, isDirectory, false));
    }

    private static void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (_processedPaths.ContainsKey(e.FullPath)) return;
        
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

            var itemsToProcess = new HashSet<(string Path, bool IsFolder, bool IsDelete)>();
            while (_taskQueue.TryDequeue(out var item))
            {
                itemsToProcess.Add(item);
            }

            if (itemsToProcess.Count == 0) continue;

            // Cleanup old entries from the ignore list to prevent memory leaks
            if (_processedPaths.Count > 500)
            {
                var cutoff = DateTime.UtcNow.AddMinutes(-10);
                foreach (var kvp in _processedPaths)
                {
                    if (kvp.Value < cutoff)
                        _processedPaths.TryRemove(kvp.Key, out _);
                }
            } else if (_processedPaths.Count > 5000)
            {
                var cutoff = DateTime.UtcNow.AddMinutes(-1);
                foreach (var kvp in _processedPaths)
                {
                    if (kvp.Value < cutoff)
                        _processedPaths.TryRemove(kvp.Key, out _);
                }
            }

            var sortedItems = itemsToProcess
                .OrderByDescending(x => x.IsFolder && x.IsDelete)
                .ThenByDescending(x => x.IsFolder)
                .ThenByDescending(x => x.IsDelete)
                .ThenBy(x => x.Path);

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
        // Mark path as processed immediately
        _processedPaths[path] = DateTime.UtcNow;

        // If it's a folder, pre-emptively mark all its current contents as processed.
        // This stops the watcher from re-triggering ScanManually for every file 
        // that was just dropped inside the folder.
        if (Directory.Exists(path))
        {
            try
            {
                foreach (var file in Directory.GetFiles(path, "*.cbz", SearchOption.AllDirectories))
                {
                    _processedPaths[file] = DateTime.UtcNow;
                }
            }
            catch { /* Directory might be locked or empty */ }
        }

        if (Globals.IsDebug)
            Console.WriteLine($"[FileWatcher] Handling creating of: {path}");
        
        await StorageScanner.ScanManually(path);
    }

    private static async Task HandleDeletion(string path, bool isFolder)
    {
        _processedPaths[path] = DateTime.UtcNow;
        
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
        _processedPaths.Clear();
        _watcher?.Dispose();
        _watcher = null;
    }
}