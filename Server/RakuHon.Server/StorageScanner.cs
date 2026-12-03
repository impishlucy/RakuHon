using System.Text.RegularExpressions;
using Kavita.AniListNet;

namespace RakuHon.Server;

public static class StorageScanner
{
    private static readonly Regex ChapterRegex = new(@"_(\d+)\.cbz$", RegexOptions.Compiled);
    
    
    public static async Task ScanAsync(AniClient anilistClient)
    {
        Console.WriteLine("Starting manga directory scan...");
        
        var mangaFolders = Directory.GetDirectories(FileServer.MangaPath);
        
        foreach (var folder in mangaFolders)
        {
            var mangaName = Path.GetFileName(folder);
            Console.WriteLine($"Scanning: {mangaName}");
            
            await ScanMangaFolder(folder, mangaName, anilistClient);
        }
        
        Console.WriteLine("Scan complete");
    }
    
    private static async Task ScanMangaFolder(string folderPath, string mangaName, AniClient anilistClient)
    {
        var cbzFiles = Directory.GetFiles(folderPath, "*.cbz");
        
        // Try to find or create manga in database
        var existingManga = await Database.GetAllMangaAsync();
        var manga = existingManga.FirstOrDefault(m => m.StoragePath == folderPath);
        
        if (manga == null)
        {
            // Query AniList for metadata using verified API
            var searchResults = await anilistClient.SearchMediaAsync(mangaName);
            var anilistManga = searchResults.Data.FirstOrDefault();
            
            if (anilistManga == null)
            {
                Console.WriteLine($"  Warning: Could not find '{mangaName}' on AniList, skipping");
                return;
            }

            var staffList = await anilistManga.GetStaffAsync();
            AniObject.Staff staff = new();
            
            foreach (var i in staffList.Data)
            {
                if (i.Role.ToLower() == "author" || i.Role.ToLower() == "creator")
                {
                    staff = i.Staff;
                    break;
                }
            }
            
            manga = new Manga
            {
                Id = anilistManga.Id,
                Title = anilistManga.Title.EnglishTitle ?? anilistManga.Title.NativeTitle,
                Author = staff.Name.FullName ?? "Author not found.",
                TotalChapters = anilistManga.Chapters,
                CoverImageUrl = anilistManga.Cover.ExtraLargeImageUrl.ToString(),
                Description = anilistManga.Description,
                Status = anilistManga.Status.GetValueOrDefault(),
                StoragePath = folderPath,
                LastUpdated = DateTime.UtcNow
            };
            
            await Database.UpsertMangaAsync(manga);
            Console.WriteLine($"  Added new manga: {manga.Title}");
        }
        
        // Scan CBZ files
        foreach (var cbzFile in cbzFiles)
        {
            var match = ChapterRegex.Match(cbzFile);
            if (!match.Success)
            {
                Console.WriteLine($"  Warning: Could not parse chapter number from {Path.GetFileName(cbzFile)}");
                continue;
            }
            
            var chapterNumber = int.Parse(match.Groups[1].Value);
            var fileInfo = new FileInfo(cbzFile);
            
            var mangaFile = new MangaFile
            {
                MangaId = manga.Id,
                ChapterNumber = chapterNumber,
                FilePath = cbzFile,
                FileSizeBytes = fileInfo.Length,
                LastModified = fileInfo.LastWriteTimeUtc
            };
            
            await Database.UpsertFileAsync(mangaFile);
        }
        
        Console.WriteLine($"  Scanned {cbzFiles.Length} chapters for {manga.Title}");
    }
}