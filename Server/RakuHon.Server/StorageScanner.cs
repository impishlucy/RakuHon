using System.Globalization;
using System.Text.RegularExpressions;
using Kavita.AniListNet;

namespace RakuHon.Server;

/// <summary>
/// Scans manga storage locations and synchronizes discovered content with the database.
/// </summary>
public static class StorageScanner
{
    // Name 2 Subtitle Vol 3 Ch 23.2 v2.cbz -> 23.2
    private static readonly Regex ChapterRegex = new(
        @"(?<![vV0-9.])(\d+(?:\.\d+)?)(?=(?:[vV]\d+(?:\.\d+)?|\D)*\.cbz$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Serializes scans so FullScan and FileWatcher can't process the same folder twice at once.
    private static readonly SemaphoreSlim ScanLock = new(1, 1);

    /// <summary>
    /// Scans every manga folder in the configured storage directory.
    /// </summary>
    public static async Task FullScan()
    {
        Console.WriteLine("[Scanner/FullScan] Starting full manga directory scan...");

        if (string.IsNullOrWhiteSpace(Globals.MangaPath) || !Directory.Exists(Globals.MangaPath))
        {
            Console.WriteLine("[Scanner/FullScan] Manga path missing or invalid.");
            return;
        }

        foreach (var folder in Directory.GetDirectories(Globals.MangaPath))
            await ScanManually(folder);

        Console.WriteLine("[Scanner/FullScan] Full scan complete");
    }

    /// <summary>
    /// Scans a manga folder or a single CBZ file.
    /// </summary>
    public static async Task ScanManually(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.Exists(path))
            return;

        await ScanLock.WaitAsync();
        try
        {
            if (Directory.Exists(path))
            {
                await ScanFolder(path);
                return;
            }

            if (!path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
                return;

            var folder = Path.GetDirectoryName(path)!;
            var manga = await Database.GetMangaByStoragePathAsync(folder);

            // Unknown folder: map the manga and take everything in it.
            if (manga is null)
            {
                await ScanFolder(folder);
                return;
            }

            // Known folder: only this one file. No folder rescan.
            var known = await Database.GetFilesByMangaIdAsync(manga.Id);
            await MapNewMangaFile(manga.Id, path, Path.GetFileName(path), known);
            await FlushMaxChapter(manga.Id, known);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] [Scanner/ScanManually] {path}: {ex.Message}");
        }
        finally
        {
            ScanLock.Release();
        }
    }

    /// <summary>
    /// Maps a folder to a manga and adds every unseen CBZ in it. One file-list query total.
    /// </summary>
    private static async Task ScanFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return;

        var manga = await Database.GetMangaByStoragePathAsync(folder) ?? await MapNewManga(folder);
        if (manga is null)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/ScanFolder] Could not map manga for {folder}");
            return;
        }

        // ONE query for the whole folder, reused for every file.
        var known = await Database.GetFilesByMangaIdAsync(manga.Id);

        var added = 0;
        foreach (var cbz in Directory.GetFiles(folder, "*.cbz"))
        {
            if (await MapNewMangaFile(manga.Id, cbz, Path.GetFileName(cbz), known))
                added++;
        }

        await FlushMaxChapter(manga.Id, known);

        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/ScanFolder] {manga.Title}: {added} new, {known.Count} total");
    }

    /// <summary>
    /// Looks up AniList metadata for a folder and creates the manga record.
    /// </summary>
    private static async Task<Manga?> MapNewManga(string folderPath)
    {
        var folderName = Path.GetFileName(folderPath);

        var media = await AniListService.SearchMangaAsync(folderName);
        if (media == null)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/MapNewManga] '{folderName}' not found on AniList");
            return null;
        }

        var staffList = await media.GetStaffAsync();
        var author = staffList.Data
            .FirstOrDefault(s => s.Role.Equals("author", StringComparison.OrdinalIgnoreCase)
                              || s.Role.Equals("creator", StringComparison.OrdinalIgnoreCase))
            ?.Staff;

        var manga = new Manga
        {
            Id = media.Id,
            Title = media.Title.EnglishTitle ?? media.Title.NativeTitle,
            Author = author?.Name.FullName ?? "Unknown",
            TotalChapters = media.Chapters ?? 0,
            CoverImageUrl = media.Cover.ExtraLargeImageUrl.ToString(),
            BannerImageUrl = media.BannerImageUrl?.ToString() ?? "",
            Description = media.Description ?? "",
            Status = media.Status.GetValueOrDefault(),
            StoragePath = folderPath,
            LastUpdated = DateTime.UtcNow,
            IsAdult = media.IsAdult
        };

        await Database.UpsertMangaAsync(manga);

        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewManga] Added manga: {manga.Title}");

        return manga;
    }

    /// <summary>
    /// Adds a CBZ if it is not already in the supplied cache. Performs no reads.
    /// </summary>
    private static async Task<bool> MapNewMangaFile(
        int mangaId, string fullPath, string fileName, List<MangaFile> known)
    {
        var match = ChapterRegex.Match(fileName);
        if (!match.Success)
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/MapNewMangaFile] No chapter number in {fileName}");
            return false;
        }

        if (!float.TryParse(match.Groups[1].Value, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var chapterNumber))
            return false;

        if (known.Any(f => Math.Abs(f.ChapterNumber - chapterNumber) < 0.001f
                        || f.FilePath == fullPath))
            return false;

        var fileInfo = new FileInfo(fullPath);
        if (!fileInfo.Exists)
            return false;

        var mangaFile = new MangaFile
        {
            MangaId = mangaId,
            ChapterNumber = chapterNumber,
            FilePath = fullPath,
            LastModified = fileInfo.LastWriteTimeUtc
        };

        await Database.UpsertFileAsync(mangaFile);

        // Keep the cache current so later files in the same batch see it.
        known.Add(mangaFile);

        if (Globals.IsDebug)
            Console.WriteLine($"[Scanner/MapNewMangaFile] Added {fileName} (ch {chapterNumber})");

        return true;
    }

    /// <summary>
    /// Writes the highest known chapter once per scan instead of once per file.
    /// </summary>
    private static async Task FlushMaxChapter(int mangaId, List<MangaFile> known)
    {
        if (known.Count == 0)
            return;

        await Database.UpdateMangaChapterAsync(mangaId, known.Max(f => f.ChapterNumber));
    }
}