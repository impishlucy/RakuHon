using Kavita.AniListNet;
using Kavita.AniListNet.Objects;
using System.Collections.Concurrent;
using Kavita.AniListNet.Parameters;

namespace RakuHon;

public static class AniListService
{
    private static AniClient? _client;
    private static readonly ConcurrentQueue<(int MangaId, int Progress)> _pendingUpdates = new();
    private static bool _isProcessing = false;
    
    public static async Task<AniClient> GetClientAsync()
    {
        if (_client != null && _client.IsAuthenticated)
        {
            return _client;
        }
        
        var token = await SecureStorageService.GetAniListTokenAsync();
        if (token == null)
        {
            throw new InvalidOperationException("Not authenticated with AniList");
        }
        
        _client = new AniClient();
        var success = await _client.TryAuthenticateAsync(token);
        
        if (!success)
        {
            throw new InvalidOperationException("Failed to authenticate with AniList");
        }
        
        // Subscribe to rate limit events
        _client.RateChanged += OnRateChanged;
        
        return _client;
    }
    
    private static void OnRateChanged(object? sender, AniRateEventArgs e)
    {
        Console.WriteLine($"AniList Rate: {e.RateRemaining}/{e.RateLimit} remaining");
        
        if (e.RateRemaining < 5 && e.RateReset.HasValue)
        {
            var waitTime = e.RateReset.Value.Subtract(DateTime.UtcNow);
            if (waitTime > TimeSpan.Zero)
            {
                Console.WriteLine($"Approaching rate limit, waiting {waitTime.TotalSeconds:F0} seconds");
                Task.Delay(waitTime).Wait();
            }
        }
    }
    
    public static async Task<MediaEntryList> GetUserLibraryAsync()
    {
        var client = await GetClientAsync();
        var user = client.AuthenticatedUser;
        
        if (user == null)
        {
            throw new InvalidOperationException("User not loaded");
        }
        
        // Get user's media list using verified API
        var list = await client.GetUserEntryCollectionAsync(user.Id, MediaType.Manga);
        
        MediaEntryList mediaList = new MediaEntryList();

        foreach (var anilistEntry in list.Lists)
        {
            if (anilistEntry.IsCustomList == false)
            {
                mediaList = anilistEntry;
                break;
            }
        }
        return mediaList;
    }
    
    public static async Task<MediaEntry?> GetMediaEntryAsync(int mediaId)
    {
        var client = await GetClientAsync();
        return await client.GetMediaEntryAsync(mediaId);
    }
    
    public static void QueueProgressUpdate(int mangaId, int progress)
    {
        _pendingUpdates.Enqueue((mangaId, progress));
        
        if (!_isProcessing)
        {
            _ = ProcessQueueAsync();
        }
    }
    
    private static async Task ProcessQueueAsync()
    {
        _isProcessing = true;
        
        while (_pendingUpdates.TryDequeue(out var update))
        {
            try
            {
                await SaveProgressToAniListAsync(update.MangaId, update.Progress);
                
                // Respect rate limits
                await Task.Delay(1000);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to update AniList progress: {ex.Message}");
                
                // Re-queue on failure
                _pendingUpdates.Enqueue(update);
                await Task.Delay(5000);
            }
        }
        
        _isProcessing = false;
    }
    
    private static async Task SaveProgressToAniListAsync(int mediaId, int progress)
    {
        var client = await GetClientAsync();
        
        var mutation = new MediaEntryMutation
        {
            Progress = progress
        };
        
        await client.SaveMediaEntryAsync(mediaId, mutation);
        Console.WriteLine($"Updated AniList progress for manga {mediaId} to chapter {progress}");
    }
    
    public static async Task SyncLibraryFromAniListAsync()
    {
        try
        {
            var anilistEntries = await GetUserLibraryAsync();
            var db = await Database.GetConnectionAsync();
            
            foreach (var anilistEntry in anilistEntries.Entries)
            {
                var existing = await db.Table<LibraryEntry>()
                    .Where(e => e.MangaId == anilistEntry.Id)
                    .FirstOrDefaultAsync();
                
                if (existing == null)
                {
                    // New entry from AniList
                    var newEntry = new LibraryEntry
                    {
                        UserId = 1, // Local user ID
                        MangaId = anilistEntry.Id,
                        CurrentChapter = anilistEntry.Progress,
                        CurrentPage = 0,
                        Score = (int?)anilistEntry.Score,
                        Status = anilistEntry.Status,
                        StartedAt = DateTime.UtcNow,
                        LastReadAt = DateTime.UtcNow
                    };
                    
                    await db.InsertAsync(newEntry);
                }
                else
                {
                    // Update if AniList has newer progress
                    if (anilistEntry.Progress > existing.CurrentChapter)
                    {
                        existing.CurrentChapter = anilistEntry.Progress;
                        existing.LastReadAt = DateTime.UtcNow;
                        await db.UpdateAsync(existing);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to sync from AniList: {ex.Message}");
        }
    }
}