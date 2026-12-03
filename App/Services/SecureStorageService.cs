namespace RakuHon;

public static class SecureStorageService
{
    private const string AuthTokenKey = "auth_token";
    private const string AniListTokenKey = "anilist_token";
    
    public static async Task<string?> GetAuthTokenAsync()
    {
        return await SecureStorage.GetAsync(AuthTokenKey);
    }
    
    public static async Task SetAuthTokenAsync(string token)
    {
        await SecureStorage.SetAsync(AuthTokenKey, token);
    }
    
    public static async Task ClearAuthTokenAsync()
    {
        SecureStorage.Remove(AuthTokenKey);
    }
    
    public static async Task<string?> GetAniListTokenAsync()
    {
        return await SecureStorage.GetAsync(AniListTokenKey);
    }
    
    public static async Task SetAniListTokenAsync(string token)
    {
        await SecureStorage.SetAsync(AniListTokenKey, token);
    }
    
    public static async Task ClearAniListTokenAsync()
    {
        SecureStorage.Remove(AniListTokenKey);
    }
}