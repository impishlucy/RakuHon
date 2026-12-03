using Kavita.AniListNet;
using Kavita.AniListNet.Objects;

namespace RakuHon.Server;

public static class AniListService
{
    private static AniClient? _client;
    
    public static AniClient GetClient()
    {
        if (_client == null)
        {
            _client = new AniClient();
            
            // Subscribe to rate limit events
            _client.RateChanged += (sender, args) =>
            {
                Console.WriteLine($"AniList Rate Limit: {args.RateRemaining}/{args.RateLimit} remaining, resets at {args.RateReset}");
                
                if (args.RateRemaining < 10)
                {
                    var waitTime = args.RateReset?.Subtract(DateTime.UtcNow) ?? TimeSpan.FromSeconds(60);
                    Console.WriteLine($"Approaching rate limit, will wait {waitTime.TotalSeconds} seconds");
                    Task.Delay(waitTime).Wait();
                }
            };
        }
        
        return _client;
    }
    
    public static async Task<Media?> SearchMangaAsync(string query)
    {
        try
        {
            var client = GetClient();
            var results = await client.SearchMediaAsync(query, new AniPaginationOptions
            {
                page = 1,
                PerPage = 5
            });
            
            return results.Data.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"AniList search failed: {ex.Message}");
            return null;
        }
    }
    
    public static async Task<Media?> GetMangaByIdAsync(int id)
    {
        try
        {
            var client = GetClient();
            var results = await client.SearchMediaAsync(id.ToString(), new AniPaginationOptions
            {
                Page = 1,
                PerPage = 1
            });
            
            return results.Data.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"AniList get failed: {ex.Message}");
            return null;
        }
    }
}