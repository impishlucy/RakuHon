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
        // Subscribe to rate limit changes
        _client.RateChanged += OnRateChanged;
        
        // Start the background processor
        _ = Task.Run(ProcessQueueAsync);
    }

    private static void OnRateChanged(object? sender, AniRateEventArgs e)
    {
        
        if (e.RetryAfter.HasValue)
        {
            _rateLimitDelay = e.RetryAfter.Value * 1000;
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
        Console.WriteLine($"AniList rate limit event received. Backing off {_rateLimitDelay/1000}s.");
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
                Console.WriteLine($"AniList request failed: {ex.Message}");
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
            var results = await _client.SearchMediaAsync(query);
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
            var results = await _client.SearchMediaAsync(id.ToString());
            return results.Data.FirstOrDefault(m => m.Id == id);
        });
    }
    
    public static void Stop()
    {
        _requestQueue.Clear();
    }
}