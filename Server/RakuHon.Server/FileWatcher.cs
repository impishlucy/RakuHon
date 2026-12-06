using System.Collections.Concurrent;

namespace RakuHon.Server;

/// <summary>
/// Provides file system monitoring for the configured manga storage directory.
/// </summary>
public static class FileWatcher
{
    private static FileSystemWatcher? _watcher;
    private static readonly ConcurrentQueue<(string Path, bool IsFolder, bool IsDelete)> _taskQueue = new();
    private static bool _isProcessorRunning;

    /// <summary>
    /// Starts monitoring the configured manga storage directory for file and directory creation or deletion events.
    /// </summary>
    public static void Start()
    {
        try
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
            
        } catch (Exception ex)
        {
            Console.WriteLine($"[Error] [FileWatcher] Exception in file watcher: {ex.Message}");
        }
    }

    /// <summary>
    /// Handles file system creation events by determining whether the created path is a directory and enqueueing it for processing.
    /// </summary>
    /// <param name="sender">The source of the file system event.</param>
    /// <param name="e">The event data containing the full path of the created file or directory.</param>
    private static void OnCreated(object sender, FileSystemEventArgs e)
    {
        var isDirectory = Directory.Exists(e.FullPath);
        _taskQueue.Enqueue((e.FullPath, isDirectory, false));
        
    }

    /// <summary>
    /// Handles file system deletion events by determining whether the deleted path represents a directory and enqueueing it for processing.
    /// </summary>
    /// <param name="sender">The source of the file system event.</param>
    /// <param name="e">The event data containing the full path of the deleted file or directory.</param>
    private static void OnDeleted(object sender, FileSystemEventArgs e)
    {
        var isDirectory = !e.FullPath.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase);
        _taskQueue.Enqueue((e.FullPath, isDirectory, true));
    }

    /// <summary>
    /// Continuously processes queued file system changes, ordering creation and deletion tasks to keep manga storage metadata synchronized.
    /// </summary>
    /// <returns>
    /// A task representing the long-running background queue processing operation.
    /// </returns>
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
        // ReSharper disable once FunctionNeverReturns
    }

    /// <summary>
    /// Handles a newly created file system entry by scanning the specified path for storage updates.
    /// </summary>
    /// <param name="path">The path of the created file or directory to scan.</param>
    /// <returns>A task that represents the asynchronous creation handling operation.</returns>
    private static async Task HandleCreation(string path)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[FileWatcher] Handling creating of: {path}");
        
        await StorageScanner.ScanManually(path);
    }

    /// <summary>
    /// Handles removal of database records associated with a deleted manga folder or CBZ file.
    /// </summary>
    /// <param name="path">The full path of the deleted folder or file.</param>
    /// <param name="isFolder">true if the deleted path is a folder; false if it is a file.</param>
    /// <returns>A task that represents the asynchronous deletion handling operation.</returns>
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

    /// <summary>
    /// Stops file system monitoring, clears pending watcher tasks, and releases watcher resources.
    /// </summary>
    public static void Stop()
    {
        _taskQueue.Clear();
        _watcher?.Dispose();
        _watcher = null;
    }
}