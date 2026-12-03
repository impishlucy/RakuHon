using System.Collections.Concurrent;

namespace RakuHon.Server;

public static class FileWatcher
{
    private static FileSystemWatcher? _watcher;
    private static readonly ConcurrentQueue<(string Path, bool IsFolder, bool IsDelete)> _taskQueue = new();
    private static bool _isProcessorRunning;

    public static void Start()
    {
        _watcher = new FileSystemWatcher(FileServer.MangaPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
        };

        // Only care about Created and Deleted as requested
        _watcher.Created += OnCreated;
        _watcher.Deleted += OnDeleted;

        _watcher.EnableRaisingEvents = true;
        Console.WriteLine("File watcher started");

        // Start the background processor exactly once
        if (!_isProcessorRunning)
        {
            _isProcessorRunning = true;
            _ = Task.Run(ProcessQueueAsync);
        }
    }

    private static void OnCreated(object sender, FileSystemEventArgs e)
    {
        // If it exists right now, it's a folder (or a file, but Directory.Exists is the safe check)
        var isDirectory = Directory.Exists(e.FullPath);
        _taskQueue.Enqueue((e.FullPath, isDirectory, false));
        Console.WriteLine($"Queued creation: {e.Name} ({(isDirectory ? "folder" : "file")})");
    }

    private static void OnDeleted(object sender, FileSystemEventArgs e)
    {
        // If it's deleted, Directory.Exists is false. We use the extension as a heuristic.
        var isDirectory = !e.FullPath.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase);
        _taskQueue.Enqueue((e.FullPath, isDirectory, true));
        Console.WriteLine($"Queued deletion: {e.Name} ({(isDirectory ? "folder" : "file")})");
    }

    private static async Task ProcessQueueAsync()
    {
        while (true)
        {
            // 1. Wait until the queue actually has items
            while (_taskQueue.IsEmpty)
            {
                await Task.Delay(500);
            }

            // 2. Debounce: wait 1 second to let rapid-fire events (like copying a folder) accumulate
            await Task.Delay(1000);

            // 3. Drain the queue completely
            var itemsToProcess = new List<(string Path, bool IsFolder, bool IsDelete)>();
            while (_taskQueue.TryDequeue(out var item))
            {
                itemsToProcess.Add(item);
            }

            if (itemsToProcess.Count == 0) continue;

            // 4. Sort by priority: Folder Deletions > Folder Creations > File Deletions > File Creations
            var sortedItems = itemsToProcess
                .OrderByDescending(x => x.IsFolder && x.IsDelete)
                .ThenByDescending(x => x.IsFolder)
                .ThenByDescending(x => x.IsDelete)
                .ThenBy(x => x.Path);

            // 5. Process
            foreach (var item in sortedItems)
            {
                try
                {
                    if (item.IsDelete)
                        await HandleDeletion(item.Path, item.IsFolder);
                    else
                        await HandleCreation(item.Path);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing {item.Path}: {ex.Message}");
                }
            }
        }
    }

    private static async Task HandleCreation(string path)
    {
        Console.WriteLine($"Processing creation: {path}");
        await StorageScanner.ScanManually(path);
    }

    private static async Task HandleDeletion(string path, bool isFolder)
    {
        Console.WriteLine($"Processing deletion: {path}");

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
                Console.WriteLine($"Deleted all file records for manga: {manga.Title}");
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
                Console.WriteLine($"Deleted file record: {Path.GetFileName(path)}");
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