using System.Text.RegularExpressions;
using Kavita.AniListNet;

namespace RakuHon.Server;

/// <summary>
/// Provides static routines for scanning manga storage locations and synchronizing discovered content with the server database.
/// </summary>
public static class StorageScanner
{
    private static readonly Regex ChapterRegex = new(@"_(\d+)\.cbz$", RegexOptions.Compiled);

    /// <summary>
    /// Scans all manga folders in the configured storage directory and synchronizes discovered manga and CBZ files with the database.
    /// </summary>
    /// <return>
    /// A task that represents the asynchronous full scan operation.
    /// </return>
    public static async Task FullScan()
    {
        Console.WriteLine("[Scanner/FullScan] Starting full manga directory scan...");
        
        var mangaFolders = Directory.GetDirectories(Globals.MangaPath);
        
        foreach (var folder in mangaFolders)
        {
            var folderName = Path.GetFileName(folder);
            
            // Check if manga exists in database
            var allManga = await Database.GetAllMangaAsync();
            var existingManga = allManga.FirstOrDefault(m => m.StoragePath == folder);
            
            // If not, create it
            if (existingManga == null)
            {
                existingManga = await MapNewManga(folder);
                if (existingManga == null)
                {
                    Console.WriteLine($"[Scanner/FullScan] Warning: Could not map manga for folder {folderName}, skipping");
                    continue;
                }
            }
            
            // Scan all CBZ files in this folder
            var cbzFiles = Directory.GetFiles(folder, "*.cbz");
            foreach (var cbzFile in cbzFiles)
            {
                var fileName = Path.GetFileName(cbzFile);
                await MapNewMangaFile(existingManga.Id, cbzFile, fileName);
            }
        }
        
        if (Globals.IsDebug)
            Console.WriteLine("[Scanner/FullScan] Full scan complete");
    }

    /// <summary>
    /// Scans a specified manga folder or CBZ file and synchronizes the discovered content with the database.
    /// </summary>
    /// <param name="path">
    /// The path to a manga directory or CBZ file to scan.
    /// </param>
    /// <return>
    /// A task that represents the asynchronous manual scan operation.
    /// </return>
    public static async Task ScanManually(string path)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/ScanManually] Scanning path: {path}");
        
        if (string.IsNullOrWhiteSpace(path) || !Path.Exists(path))
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/ScanManually] Invalid path: {path}");
            return;
        }

        var isDirectory = Directory.Exists(path);
        
        if (isDirectory)
        {
            // It's a folder - check if manga exists
            var allManga = await Database.GetAllMangaAsync();
            var existingManga = allManga.FirstOrDefault(m => m.StoragePath == path);
            
            if (existingManga == null)
            {
                // New manga folder - create it and scan all files
                existingManga = await MapNewManga(path);
                if (existingManga == null)
                {
                    if (Globals.IsDebug)
                        Console.WriteLine($"[Scanner/ScanManually] Warning: Could not map manga for folder {path}");
                    return;
                }
                
                // Scan all CBZ files in this new folder
                var cbzFiles = Directory.GetFiles(path, "*.cbz");
                foreach (var cbzFile in cbzFiles)
                {
                    var fileName = Path.GetFileName(cbzFile);
                    await MapNewMangaFile(existingManga.Id, cbzFile, fileName);
                }
                
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/ScanManually] Added new manga {existingManga.Title} with {cbzFiles.Length} chapters");
            }
            else
            {
                // Existing manga folder - just scan for new files
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/ScanManually] Scanning existing manga folder: {path}");
                
                var cbzFiles = Directory.GetFiles(path, "*.cbz");
                foreach (var cbzFile in cbzFiles)
                {
                    var fileName = Path.GetFileName(cbzFile);
                    await MapNewMangaFile(existingManga.Id, cbzFile, fileName);
                }
            }
        }
        else
        {
            // It's a file - must be a CBZ
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/ScanManually] Scanning file: {path}");
            
            if (!path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
            {
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/ScanManually] Invalid file: {path}");
                return;
            }
            
            var folder = Path.GetDirectoryName(path)!;
            var fileName = Path.GetFileName(path);
            
            // Check if parent manga exists
            var allManga = await Database.GetAllMangaAsync();
            var existingManga = allManga.FirstOrDefault(m => m.StoragePath == folder);
            
            if (existingManga == null)
            {
                // Parent manga doesn't exist - create it first
                existingManga = await MapNewManga(folder);
                if (existingManga == null)
                {
                    if (Globals.IsDebug)
                        Console.WriteLine($"[Scanner/ScanManually] Warning: Could not map manga for folder {folder}");
                    return;
                }
                
                // Now scan all files in the folder (including this one)
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/ScanManually] Scanning folder: {folder}");
                
                var cbzFiles = Directory.GetFiles(folder, "*.cbz");
                foreach (var cbzFile in cbzFiles)
                {
                    var cbzFileName = Path.GetFileName(cbzFile);
                    await MapNewMangaFile(existingManga.Id, cbzFile, cbzFileName);
                }
            }
            else
            {
                // Parent manga exists - just add this file
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/ScanManually] Scanning file: {path}");
                
                await MapNewMangaFile(existingManga.Id, path, fileName);
            }
        }
    }

    /// <summary>
    /// Maps a new manga folder to AniList metadata, creates a manga record, saves it to the database, and returns the created manga.
    /// </summary>
    /// <param name="folderPath">
    /// The path to the folder containing the manga files.
    /// </param>
    /// <return>
    /// A task that represents the asynchronous mapping operation. The task result contains the created manga, or null if no matching AniList entry is found.
    /// </return>
    private static async Task<Manga?> MapNewManga(string folderPath)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewManga] Scanning folder: {folderPath}");
        
        var folderName = Path.GetFileName(folderPath);
        
        // Search AniList for this manga
        var media = await AniListService.SearchMangaAsync(folderName);
        if (media == null)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/MapNewManga] Warning: Could not find '{folderName}' on AniList");
            return null;
        }

        // Get staff information
        var staffList = await media.GetStaffAsync();
        var author = staffList.Data
            .FirstOrDefault(s => s.Role.ToLower() == "author" || s.Role.ToLower() == "creator")
            ?.Staff;

        // Create manga object
        var manga = new Manga
        {
            Id = media.Id,
            Title = media.Title.EnglishTitle ?? media.Title.NativeTitle,
            Author = author?.Name.FullName ?? "Unknown",
            TotalChapters = media.Chapters ?? 0,
            CoverImageUrl = media.Cover.ExtraLargeImageUrl.ToString(),
            Description = media.Description ?? "",
            Status = media.Status.GetValueOrDefault(),
            StoragePath = folderPath,
            LastUpdated = DateTime.UtcNow,
            IsAdult = media.IsAdult
        };

        // Save to database
        await Database.UpsertMangaAsync(manga);
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewManga] Added new manga: {manga.Title}");
        
        return manga;
    }

    /// <summary>
    /// Maps a newly discovered CBZ manga file to the specified manga by extracting its chapter number and adding it to the database when it does not already exist.
    /// </summary>
    /// <param name="mangaId">
    /// The identifier of the manga to associate with the discovered file.
    /// </param>
    /// <param name="fullPath">
    /// The full file system path to the CBZ file.
    /// </param>
    /// <param name="fileName">
    /// The name of the CBZ file used to parse the chapter number.
    /// </param>
    /// <return>
    /// A task that represents the asynchronous file mapping operation.
    /// </return>
    private static async Task MapNewMangaFile(int mangaId, string fullPath, string fileName)
    {
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewMangaFile] Scanning file: {fullPath}");
        
        // Extract chapter number from filename
        var match = ChapterRegex.Match(fileName);
        if (!match.Success)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/MapNewMangaFile] Warning: Could not parse chapter number from {fileName}");
            return;
        }

        var chapterNumber = int.Parse(match.Groups[1].Value);
        
        // Check if this chapter already exists
        var existingFiles = await Database.GetFilesByMangaIdAsync(mangaId);
        var existingFile = existingFiles.FirstOrDefault(f => f.ChapterNumber == chapterNumber);
        
        if (existingFile != null)
        {
            // File already exists, skip
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/MapNewMangaFile] Skipping existing file: {fullPath}");
            return;
        }

        // Get file info
        var fileInfo = new FileInfo(fullPath);
        
        // Create new file entry
        var mangaFile = new MangaFile
        {
            MangaId = mangaId,
            ChapterNumber = chapterNumber,
            FilePath = fullPath,
            LastModified = fileInfo.LastWriteTimeUtc
        };
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewMangaFile] Adding new file: {mangaFile.FilePath} to Database.");

        // Save to database
        await Database.UpsertFileAsync(mangaFile);
        
        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewMangaFile] Added file {mangaFile.FilePath} to Database.");
    }
}