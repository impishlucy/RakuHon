namespace RakuHon;

/// <summary>
/// Provides authentication helpers for signing in to AniList and managing the stored AniList access token.
/// </summary>
public static class AniListAuth
{
    private const string AniListAuthUrl = "https://anilist.co/api/v2/oauth/authorize";
    private const string RedirectUri = "rakuhon://auth";

    /// <summary>
    /// Starts the AniList OAuth implicit sign-in flow and stores the returned access token securely when authentication succeeds.
    /// </summary>
    /// <return>
    /// A task that resolves to the AniList access token if authentication succeeds; otherwise, <c>null</c> if authentication is canceled or no token is returned.
    /// </return>
    public static async Task<string?> LoginAsync()
    {
        try
        {
            var authUrl = $"{AniListAuthUrl}?client_id={Secret.AniListClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&response_type=token";
            
            var result = await WebAuthenticator.AuthenticateAsync(
                new Uri(authUrl),
                new Uri(RedirectUri));
            
            if (result.Properties.TryGetValue("access_token", out var token))
            {
                if (token != null)
                {
                    await SecureStorageService.SetAniListTokenAsync(token);
                    return token;
                }
            }
            
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>
    /// Retrieves the stored AniList access token from secure storage.
    /// </summary>
    /// <return>
    /// The stored AniList access token if one exists; otherwise, null.
    /// </return>
    public static async Task<string?> GetToken()
    {
        return await SecureStorage.GetAsync("anilist_token");
    }
}