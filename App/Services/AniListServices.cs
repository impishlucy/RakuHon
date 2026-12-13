using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kavita.AniListNet;
using Kavita.AniListNet.Objects;
using Kavita.AniListNet.Parameters;
using Microsoft.Maui.Networking;

namespace RakuHon;

/// <summary>
/// AniList integration. Every AniList request is funnelled through one priority queue
/// (ProcessQueueAsync), so calls are serialized, rate-limit aware, and never overlap.
/// Higher priority runs first; within one priority the oldest entry runs first.
/// </summary>
public static class AniListService
{
    public static bool IsConnected { get; private set; } = false;
    
    /// <summary>
    /// Priority levels used by the AniList request queue to order queued work.
    /// Interactive operations are processed before synchronization work, while progress
    /// updates use the lowest priority.
    /// </summary>
    public static class Priorities
    {
       public const int Interactive = 3;
       public const int Sync = 2;
       public const int Progress = 1;
    }
    
    private const int ThroughputDelayMs = 1000;
    private const int MaxProgressAttempts = 3;

    private sealed class QueuedWork
    {
        public long Id;
        public int Priority;
        public Func<Task> Action = null!;
    }

    private static AniClient? _client;

    // Queue state. _nextId is the "when was it added" counter, assigned under _queueLock.
    private static readonly object _queueLock = new();
    private static readonly List<QueuedWork> _queue = new();
    private static long _nextId;
    private static readonly SemaphoreSlim _queueSignal = new(0);

    private static readonly object _startLock = new();
    private static bool _isProcessing;

    // Set by the RateChanged event, honoured by the pump before each item.
    private static readonly object _rateLock = new();
    private static DateTime _pauseUntilUtc = DateTime.MinValue;

    // PUBLIC API

    /// <summary>
    /// Gets an authenticated AniList client with interactive queue priority.
    /// </summary>
    /// <return>A task that returns the authenticated AniList client, or null if authentication cannot be completed.</return>
    public static Task<AniClient?> GetClientAsync()
        => EnqueueAsync(Priorities.Interactive, GetClientCoreAsync);

    /// <summary>
    /// Gets the authenticated user's AniList manga library with interactive queue priority.
    /// </summary>
    /// <return>A task that returns the authenticated user's AniList manga library, or null if it cannot be retrieved.</return>
    public static Task<MediaEntryList?> GetUserLibraryAsync()
        => FetchUserLibraryAsync(Priorities.Interactive);

    /// <summary>
    /// Gets the authenticated user's AniList media list entry for the specified media item.
    /// The request is queued as an interactive AniList operation.
    /// </summary>
    /// <param name="mediaId">The AniList media identifier to retrieve the entry for.</param>
    /// <returns>A task that returns the media entry when found; otherwise, null.</returns>
    public static Task<MediaEntry?> GetMediaEntryAsync(int mediaId)
        => EnqueueAsync(Priorities.Interactive, () => GetMediaEntryCoreAsync(mediaId));

    /// <summary>
    /// Queues a fire-and-forget AniList reading progress update to be processed by the request queue.
    /// </summary>
    /// <param name="mangaId">The AniList media identifier for the manga to update.</param>
    /// <param name="progress">The reading progress value to push to AniList.</param>
    public static void QueueProgressUpdate(int mangaId, float progress)
        => Enqueue(Priorities.Progress, () => PushProgressWithRetryAsync(mangaId, progress, 1));


    /// <summary>
    /// Synchronizes the local library with the user's AniList library entries.
    /// </summary>
    public static void SyncLibraryFromAniList()
        => Enqueue(Priorities.Sync, SyncLibraryFromAniListAsync);

    /// <summary>
    /// Synchronizes the local library with the user's AniList library entries.
    /// </summary>
    /// <return>A task that represents the asynchronous synchronization operation.</return>
    private static async Task SyncLibraryFromAniListAsync()
    {
        try
        {
            var anilistEntries = await FetchUserLibraryAsync(Priorities.Sync);
            if (anilistEntries == null) return;

            var db = await Database.GetConnectionAsync();

            foreach (var anilistEntry in anilistEntries.Entries)
            {
                var existing = await db.Table<LibraryEntry>()
                    .Where(e => e.MangaId == anilistEntry.Id)
                    .Where(e => e.UserId == SettingsService.UserID)
                    .FirstOrDefaultAsync();

                if (existing == null)
                {
                    // New entry from AniList
                    var newEntry = new LibraryEntry
                    {
                        UserId = SettingsService.UserID, // Local user ID
                        MangaId = anilistEntry.Id,
                        CurrentChapter = anilistEntry.Progress,
                        CurrentPage = 0,
                        Score = anilistEntry.Score,
                        Status = anilistEntry.Status,
                        StartedAt = anilistEntry.StartDate.ToDateTime(),
                        LastReadAt = null
                    };
                    await db.InsertAsync(newEntry);
                    await ApiClient.UpdateProgressAsync(newEntry);
                }
                else
                {
                    // Update if AniList has newer progress
                    if (anilistEntry.Progress > existing.CurrentChapter)
                    {
                        existing.CurrentChapter = anilistEntry.Progress;
                        existing.Status = anilistEntry.Status;
                        
                        await db.UpdateAsync(existing);
                        await ApiClient.UpdateProgressAsync(existing);
                    }
                }
            }
            await db.CloseAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to sync from AniList: {ex.Message}");
        }
    }

    // INTERNAL METHODS

    /// <summary>
    /// Enqueues asynchronous work to be processed by the AniList priority queue and returns a task representing its result.
    /// </summary>
    /// <typeparam name="T">The type of result produced by the queued work.</typeparam>
    /// <param name="priority">The priority used to order the work within the queue.</param>
    /// <param name="work">The asynchronous operation to execute when the queued item is processed.</param>
    /// <return>A task that completes with the result of the queued work, or faults if the work throws an exception.</return>
    private static Task<T> EnqueueAsync<T>(int priority, Func<Task<T>> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        Enqueue(priority, async () =>
        {
            try
            {
                tcs.TrySetResult(await work());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        return tcs.Task;
    }

    /// <summary>
    /// Adds asynchronous work to the AniList request queue and starts the queue processor if needed.
    /// </summary>
    /// <param name="priority">The priority used to order the queued work.</param>
    /// <param name="action">The asynchronous operation to execute when the work item is processed.</param>
    private static void Enqueue(int priority, Func<Task> action)
    {
        lock (_queueLock)
        {
            _queue.Add(new QueuedWork
            {
                Id = _nextId++,
                Priority = priority,
                Action = action
            });
        }

        _queueSignal.Release();
        EnsureProcessorRunning();
    }

    /// <summary>
    /// Ensures the AniList request queue processor is running, starting it if no processor is currently active.
    /// </summary>
    private static void EnsureProcessorRunning()
    {
        if (_isProcessing) return;

        lock (_startLock)
        {
            if (_isProcessing) return;
            _isProcessing = true;
            _ = Task.Run(ProcessQueueAsync);
        }
    }

    /// <summary>
    /// Removes and returns the next queued AniList work item, selecting the highest-priority item and preserving insertion order among items with the same priority.
    /// </summary>
    /// <return>The next queued work item, or null if the queue is empty.</return>
    private static QueuedWork? TakeNext()
    {
        lock (_queueLock)
        {
            if (_queue.Count == 0) return null;

            var next = _queue
                .OrderByDescending(w => w.Priority)
                .ThenBy(w => w.Id)
                .First();

            _queue.Remove(next);
            return next;
        }
    }

    /// <summary>
    /// Processes queued AniList operations sequentially, honoring priority order and rate-limit delays.
    /// </summary>
    /// <return>A task that represents the long-running queue processing operation.</return>
    private static async Task ProcessQueueAsync()
    {
        while (true)
        {
            await _queueSignal.WaitAsync();

            while (true)
            {
                if (Connectivity.NetworkAccess is not NetworkAccess.Internet)
                {
                    // Remove non-background calls from queue, then exit and back off 5 minutes.
                    _queue.RemoveAll(w => w.Priority == Priorities.Interactive);
                    _pauseUntilUtc = DateTime.UtcNow.AddMinutes(5);
                    break;
                }
                
                var work = TakeNext();
                if (work is null) break;

                await WaitIfRateLimitedAsync();

                try
                {
                    await work.Action();
                }
                catch (Exception ex)
                {
                    // Never let one bad item kill the pump.
                    Console.WriteLine($"AniList queue item failed: {ex.Message}");
                }

                await Task.Delay(ThroughputDelayMs);
            }
        }
        // ReSharper disable once FunctionNeverReturns
    }

    /// <summary>
    /// Fetches the authenticated user's AniList library using the specified queue priority.
    /// </summary>
    /// <param name="priority">The priority used to order the library fetch request within the AniList queue.</param>
    /// <return>A task that returns the user's AniList media entry list, or null if the library cannot be retrieved.</return>
    private static Task<MediaEntryList?> FetchUserLibraryAsync(int priority)
        => EnqueueAsync(priority, GetUserLibraryCoreAsync);

    /// <summary>
    /// Waits asynchronously until the current AniList rate-limit pause has elapsed.
    /// </summary>
    /// <return>A task that completes when requests may continue.</return>
    private static async Task WaitIfRateLimitedAsync()
    {
        while (true)
        {
            DateTime until;
            lock (_rateLock)
            {
                until = _pauseUntilUtc;
            }

            var wait = until - DateTime.UtcNow;
            if (wait <= TimeSpan.Zero) return;

            await Task.Delay(wait);
            // Loop: a newer RateChanged event may have pushed the reset further out.
        }
    }

    /// <summary>
    /// Handles AniList rate limit updates and pauses queued requests when the remaining request count is low.
    /// </summary>
    /// <param name="sender">The source of the rate change event.</param>
    /// <param name="e">The event data containing the current rate limit, remaining requests, and reset time.</param>
    private static void OnRateChanged(object? sender, AniRateEventArgs e)
    {
        Console.WriteLine($"AniList Rate: {e.RateRemaining}/{e.RateLimit} remaining");

        if (e.RateRemaining < 5 && e.RateReset.HasValue)
        {
            var reset = e.RateReset.Value;
            if (reset <= DateTime.UtcNow) return;

            lock (_rateLock)
            {
                if (reset > _pauseUntilUtc) _pauseUntilUtc = reset;
            }

            Console.WriteLine($"Approaching rate limit, pausing queue until {reset:HH:mm:ss} UTC");
        }
    }

    // CORE (already running on the queue — never call the public wrappers here)

    /// <summary>
    /// Gets an authenticated AniList client, reusing the existing authenticated client when available.
    /// </summary>
    /// <return>A task that returns the authenticated AniList client, or null if authentication, token retrieval, or network access fails.</return>
    private static async Task<AniClient?> GetClientCoreAsync()
    {
        if (_client != null && _client.IsAuthenticated)
        {
            IsConnected = true;
            return _client;
        }
        IsConnected = false;

        var token = await SecStorage.GetAniListTokenAsync();
        if (string.IsNullOrEmpty(token))
        {
            Globals.RaiseError("Not authenticated with AniList.");
            return null;
        }

        if (Connectivity.NetworkAccess is not NetworkAccess.Internet)
        {
            Globals.RaiseError("Internet connection unavailable.");
            return null;
        }

        _client = new AniClient();
        var success = await _client.TryAuthenticateAsync(token);
        if (!success)
        {
            Globals.RaiseError("Failed to authenticate with AniList");
            return null;
        }

        IsConnected = true;
        // Subscribe to rate limit events
        _client.RateChanged += OnRateChanged;
        return _client;
    }

    /// <summary>
    /// Retrieves the authenticated user's AniList manga library from the AniList API.
    /// </summary>
    /// <return>A task that returns the first non-custom media entry list for the authenticated user, or null if the client or user cannot be resolved.</return>
    private static async Task<MediaEntryList?> GetUserLibraryCoreAsync()
    {
        var client = await GetClientCoreAsync();
        if (client == null) return null;

        var user = client.AuthenticatedUser;
        if (user == null)
        {
            Globals.RaiseError("User not found by AniList.");
            return null;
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

    /// <summary>
    /// Gets the authenticated user's AniList media list entry for the specified media item.
    /// </summary>
    /// <param name="mediaId">The AniList media identifier to retrieve the entry for.</param>
    /// <return>A task that returns the media entry when found; otherwise, null if the client is unavailable or no entry exists.</return>
    private static async Task<MediaEntry?> GetMediaEntryCoreAsync(int mediaId)
    {
        var client = await GetClientCoreAsync();
        if (client == null) return null;

        return await client.GetMediaEntryAsync(mediaId);
    }

    /// <summary>
    /// Saves the specified reading progress for a media entry to AniList.
    /// </summary>
    /// <param name="mediaId">The AniList media identifier for the manga entry to update.</param>
    /// <param name="progress">The chapter progress value to save.</param>
    /// <return>A task that represents the asynchronous save operation.</return>
    private static async Task SaveProgressToAniListAsync(int mediaId, float progress)
    {
        var client = await GetClientCoreAsync();
        if (client == null)
        {
            // Transient (no token / offline) — let the retry path handle it.
            throw new InvalidOperationException("No authenticated AniList client available.");
        }

        var mutation = new MediaEntryMutation
        {
            Progress = (int)progress
        };

        await client.SaveMediaEntryAsync(mediaId, mutation);
        Console.WriteLine($"Updated AniList progress for manga {mediaId} to chapter {progress}");
    }

    /// <summary>
    /// Attempts to push AniList reading progress and requeues the update until it succeeds or the maximum retry count is reached.
    /// </summary>
    /// <param name="mangaId">The AniList media identifier for the manga to update.</param>
    /// <param name="progress">The reading progress value to push to AniList.</param>
    /// <param name="attempt">The current retry attempt number.</param>
    /// <return>A task that represents the asynchronous progress update operation.</return>
    private static async Task PushProgressWithRetryAsync(int mangaId, float progress, int attempt)
    {
        try
        {
            await SaveProgressToAniListAsync(mangaId, progress);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to update AniList progress: {ex.Message}");

            if (attempt >= MaxProgressAttempts)
            {
                Console.WriteLine($"Giving up on AniList progress for manga {mangaId} after {attempt} attempts.");
                return;
            }

            Enqueue(Priorities.Progress, () => PushProgressWithRetryAsync(mangaId, progress, attempt + 1));
        }
    }
}