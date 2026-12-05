using System.Collections.Concurrent;
using Kavita.AniListNet;
using Kavita.AniListNet.Objects;

namespace RakuHon.Server;

public static class AniListService
{
    private static readonly AniClient _client = new();
    private static readonly ConcurrentQueue<Func<Task>> _requestQueue = new();
    private static int _rateLimitDelay = 2100;

    public static void Start()
    {
        if (Globals.IsDebug)
            Console.WriteLine("[AniList] Starting AniList Service");
        
        // Subscribe to rate limit changes
        _client.RateChanged += OnRateChanged;
        
        // Start the background processor
        _ = Task.Run(ProcessQueueAsync);
    }

    private static void OnRateChanged(object? sender, AniRateEventArgs e)
    {
        int newRateLimit = e.RateLimit * 1000;
        
        if (newRateLimit == _rateLimitDelay)
            return;
        
        if (e.RetryAfter.HasValue)
        {
            _rateLimitDelay = newRateLimit;
            if (_rateLimitDelay < 2000)
            {
                _rateLimitDelay = 2100;
            }
        }
        else
        {
            _rateLimitDelay = 60000 / e.RateLimit;
            if (_rateLimitDelay < 2000)
            {
                _rateLimitDelay = 2100;
            }
        }
        
        if (Globals.IsDebug)
            Console.WriteLine($"[AniList] Rate limit event received. Backing off {_rateLimitDelay/1000}s.");
    }

    private static async Task ProcessQueueAsync()
    {
        while (true)
        {
            if (_requestQueue.TryDequeue(out var task))
            {
                // Respect rate limiting
                await Task.Delay(_rateLimitDelay);
                await task();
            }
            else
            {
                // Wait for a second before checking again
                await Task.Delay(1000);
            }
        }
    }

    private static Task<T> EnqueueRequest<T>(Func<Task<T>> request)
    {
        var tcs = new TaskCompletionSource<T>();
        
        _requestQueue.Enqueue(async () =>
        {
            try
            {
                var result = await request();
                tcs.SetResult(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] [AniList] API request failed: {ex.Message}");
                tcs.SetException(ex);
            }
        });

        return tcs.Task;
    }

    /// <summary>
    /// Searches AniList for a manga by title. Returns the raw Media object for mapping.
    /// </summary>
    public static Task<Media?> SearchMangaAsync(string query)
    {
        return EnqueueRequest(async () =>
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[AniList] Searching for manga: {query}");

            var results = await _client.SearchMediaAsync(query);
            
            if (Globals.IsDebug && results.Data.Any())
                Console.WriteLine($"[AniList] Found {results.Data.FirstOrDefault()?.Title} results for query: {query}");
            
            return results.Data.FirstOrDefault();
        });
    }

    /// <summary>
    /// Gets a specific manga by its AniList ID.
    /// </summary>
    public static Task<Media?> GetMangaByIdAsync(int id)
    {
        return EnqueueRequest(async () =>
        {
            if (Globals.IsDebug)
                Console.WriteLine($"[AniList] Searching for AniList ID: {id}");

            var results = await _client.SearchMediaAsync(id.ToString());
            
            if (Globals.IsDebug && results.Data.Any())
                Console.WriteLine($"[AniList] Found {results.Data.FirstOrDefault()?.Title} results for query: {id}");
            
            return results.Data.FirstOrDefault(m => m.Id == id);
        });
    }
    
    /// <summary>
    /// Rescans every manga in the database to update their metadata.
    /// </summary>
    public static async Task RescanMangaMetadata()
    {
        if (Globals.IsDebug)
            Console.WriteLine("[AniList] Rescanning manga metadata");
        
        var mangaList = await Database.GetAllMangaAsync();
        foreach (var i in mangaList)
        {
            // Search AniList for this manga
            var media = await GetMangaByIdAsync(i.Id);
            if (media == null)
            {
                if (Globals.IsDebug)
                    Console.WriteLine($"[Scanner/Rescan] Error: Could not find '{i.Title}' on AniList anymore ?");
                continue;
            }

            // Get staff information media.GetStaffAsync
            var staffList = await EnqueueRequest(async () => await media.GetStaffAsync());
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
                StoragePath = i.StoragePath,
                LastUpdated = DateTime.UtcNow,
                IsAdult = media.IsAdult
            };
            
            if (Globals.IsDebug)
                Console.WriteLine($"[Scanner/Rescan] Rescanned '{i.Title}'");
            
            await Database.UpsertMangaAsync(manga);
        }
        
        if (Globals.IsDebug)
            Console.WriteLine("[AniList] Rescan complete");
    }
    
    public static void Stop()
    {
        _requestQueue.Clear();
    }
}