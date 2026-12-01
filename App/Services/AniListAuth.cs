namespace RakuHon.Services;

public static class AniListAuth
{
    private const string CallbackScheme = "rakuhon://auth";

    public static async Task<string?> LoginAsync()
    {
        try
        {
            // Use the constant from your Secrets file
            var startUrl = new Uri($"https://anilist.co/api/v2/oauth/authorize?client_id={Secret.AniListClientId}&response_type=token");
            var endUrl = new Uri(CallbackScheme);

            var result = await WebAuthenticator.Default.AuthenticateAsync(startUrl, endUrl);

            if (result.Properties.TryGetValue("access_token", out var token))
            {
                // FIXED: Preferences.Get/Set (No .Default)
                Preferences.Set("anilist_token", token);
                return token;
            }

            return null;
        }
        catch (TaskCanceledException)
        {
            return null; // User cancelled
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Login failed: {ex.Message}");
            return null;
        }
    }

    public static string? GetToken()
    {
        return Preferences.Get("anilist_token", "");
    }

    public static void Logout()
    {
        Preferences.Remove("anilist_token");
    }
}