namespace RakuHon;

public static class AniListAuth
{
    private const string AniListAuthUrl = "https://anilist.co/api/v2/oauth/authorize";
    private const string RedirectUri = "rakuhon://auth";
    
    public static async Task<string?> LoginAsync()
    {
        try
        {
            var authUrl = $"{AniListAuthUrl}?client_id={Secret.AniListClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&response_type=code";
            
            var result = await WebAuthenticator.AuthenticateAsync(
                new Uri(authUrl),
                new Uri(RedirectUri));
            
            if (result.Properties.TryGetValue("code", out var code))
            {
                var token = await ExchangeCodeForTokenAsync(code);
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
    
    public static string? GetToken()
    {
        return SecureStorage.GetAsync("anilist_token").GetAwaiter().GetResult();
    }
    
    public static void Logout()
    {
        SecureStorage.Remove("anilist_token");
    }
    
    private static async Task<string?> ExchangeCodeForTokenAsync(string code)
    {
        // In a real implementation, this would call AniList's token endpoint
        // For now, return the code as a placeholder
        return code;
    }
}