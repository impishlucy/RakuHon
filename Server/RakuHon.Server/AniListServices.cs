using System.Collections.Concurrent;
using Kavita.AniListNet;
using Kavita.AniListNet.Objects;

namespace RakuHon.Server;

/// <summary>
/// Provides static operations for retrieving and refreshing manga metadata from AniList.
/// </summary>
public static class AniListService
{
    private static readonly AniClient _client = new();
    private static readonly ConcurrentQueue<Func<Task>> _requestQueue = new();
    private static int _rateLimitDelay = 2100;

    /// <summary>
    /// Starts the AniList service, subscribes to rate limit updates, and launches the background queue processor.
    /// </summary>
    public static void Start()
    {
        if (Globals.IsDebug)
            Console.WriteLine("[AniList] Starting AniList Service");
        
        // Subscribe to rate limit changes
        _client.RateChanged += OnRateChanged;
        
        // Start the background processor
        _ = Task.Run(ProcessQueueAsync);
    }

    /// <summary>
    /// Handles AniList rate limit changes and adjusts the request delay used by the service.
    /// </summary>
    /// <param name="sender">The source of the rate change event.</param>
    /// <param name="e">The event data containing the current rate limit and optional retry delay.</param>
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

    /// <summary>
    /// Continuously processes queued AniList requests, applying the configured rate-limit delay before each request and waiting briefly when the queue is empty.
    /// </summary>
    /// <return>A task representing the long-running background queue processing operation.</return>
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
        // ReSharper disable once FunctionNeverReturns
    }

    /// <summary>
    /// Queues an asynchronous AniList API request for sequential processing and returns a task that completes with the request result.
    /// </summary>
    /// <typeparam name="T">The type of result produced by the queued request.</typeparam>
    /// <param name="request">The asynchronous request to enqueue and execute.</param>
    /// <returns>A task that represents the queued request and completes with its result or exception.</returns>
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
    /// Searches AniList for manga matching the specified query and returns the first matching result.
    /// </summary>
    /// <param name="query">The manga title or search text to query on AniList.</param>
    /// <returns>A task that resolves to the first matching manga media result, or null if no result is found.</returns>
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
    /// Retrieves manga metadata from AniList for the specified AniList media ID.
    /// </summary>
    /// <param name="id">The AniList media ID of the manga to retrieve.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the matching manga media, or null if no matching entry is found.</returns>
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
    /// Refreshes metadata for all stored manga by retrieving updated AniList details and saving the refreshed records.
    /// </summary>
    /// <return>
    /// A task that represents the asynchronous rescan operation.
    /// </return>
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
                TotalChapters = media.Chapters ?? 0,
                CoverImageUrl = media.Cover.ExtraLargeImageUrl.ToString(),
                BannerImageUrl = media.BannerImageUrl?.ToString() ?? "",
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

    /// <summary>
    /// Stops the AniList service by clearing any pending queued requests.
    /// </summary>
    public static void Stop()
    {
        _requestQueue.Clear();
    }
}