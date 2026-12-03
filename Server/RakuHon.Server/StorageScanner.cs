using System.Text.RegularExpressions;
using Kavita.AniListNet;

namespace RakuHon.Server;

public static class StorageScanner
{
    private static readonly Regex ChapterRegex = new(@"_(\d+)\.cbz$", RegexOptions.Compiled);

    /// <summary>
    /// Scans the entire manga directory. Only run on startup or when manually triggered.
    /// </summary>
    public static async Task FullScan()
    {
        Console.WriteLine("Starting full manga directory scan...");
        
        var mangaFolders = Directory.GetDirectories(FileServer.MangaPath);
        
        foreach (var folder in mangaFolders)
        {
            var folderName = Path.GetFileName(folder);
            Console.WriteLine($"Scanning folder: {folderName}");
            
            // Check if manga exists in database
            var allManga = await Database.GetAllMangaAsync();
            var existingManga = allManga.FirstOrDefault(m => m.StoragePath == folder);
            
            // If not, create it
            if (existingManga == null)
            {
                existingManga = await MapNewManga(folder);
                if (existingManga == null)
                {
                    Console.WriteLine($"  Warning: Could not map manga for folder {folderName}, skipping");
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
            
            Console.WriteLine($"  Processed {cbzFiles.Length} files for {existingManga.Title}");
        }
        
        Console.WriteLine("Full scan complete");
    }

    /// <summary>
    /// Scans a specific path (file or folder). Handles both intelligently.
    /// </summary>
    public static async Task ScanManually(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.Exists(path))
        {
            Console.WriteLine($"Invalid path: {path}");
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
                    Console.WriteLine($"Warning: Could not map manga for folder {path}");
                    return;
                }
                
                // Scan all CBZ files in this new folder
                var cbzFiles = Directory.GetFiles(path, "*.cbz");
                foreach (var cbzFile in cbzFiles)
                {
                    var fileName = Path.GetFileName(cbzFile);
                    await MapNewMangaFile(existingManga.Id, cbzFile, fileName);
                }
                
                Console.WriteLine($"Added new manga {existingManga.Title} with {cbzFiles.Length} chapters");
            }
            else
            {
                // Existing manga folder - just scan for new files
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
            if (!path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"Not a CBZ file: {path}");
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
                    Console.WriteLine($"Warning: Could not map manga for folder {folder}");
                    return;
                }
                
                // Now scan all files in the folder (including this one)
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
                await MapNewMangaFile(existingManga.Id, path, fileName);
            }
        }
    }

    /// <summary>
    /// Creates a new manga entry from a folder path using AniList metadata.
    /// </summary>
    private static async Task<Manga?> MapNewManga(string folderPath)
    {
        var folderName = Path.GetFileName(folderPath);
        
        // Search AniList for this manga
        var media = await AniListService.SearchMangaAsync(folderName);
        if (media == null)
        {
            Console.WriteLine($"  Warning: Could not find '{folderName}' on AniList");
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
            TotalChapters = media.Chapters,
            CoverImageUrl = media.Cover.ExtraLargeImageUrl.ToString(),
            Description = media.Description ?? "",
            Status = media.Status.GetValueOrDefault(),
            StoragePath = folderPath,
            LastUpdated = DateTime.UtcNow
        };

        // Save to database
        await Database.UpsertMangaAsync(manga);
        Console.WriteLine($"  Added new manga: {manga.Title}");
        
        return manga;
    }

    /// <summary>
    /// Maps a CBZ file to a manga entry if it doesn't already exist.
    /// </summary>
    private static async Task MapNewMangaFile(int mangaId, string fullPath, string fileName)
    {
        // Extract chapter number from filename
        var match = ChapterRegex.Match(fileName);
        if (!match.Success)
        {
            Console.WriteLine($"  Warning: Could not parse chapter number from {fileName}");
            return;
        }

        var chapterNumber = int.Parse(match.Groups[1].Value);
        
        // Check if this chapter already exists
        var existingFiles = await Database.GetFilesByMangaIdAsync(mangaId);
        var existingFile = existingFiles.FirstOrDefault(f => f.ChapterNumber == chapterNumber);
        
        if (existingFile != null)
        {
            // File already exists, skip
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

        // Save to database
        await Database.UpsertFileAsync(mangaFile);
        Console.WriteLine($"  Added chapter {chapterNumber}");
    }
}