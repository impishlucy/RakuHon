namespace RakuHon;

/// <summary>
/// Provides centralized access to securely stored credentials and authentication tokens used by the application.
/// </summary>
public static class SecStorage
{
    private const string AuthTokenKey = "auth_token";
    private const string AniListTokenKey = "anilist_token";
    private const string ApiUserPassword = "api_user_password";

    /// <summary>
    /// Retrieves the saved API user password from secure storage.
    /// </summary>
    /// <return>
    /// A task that completes with the stored user password, or <c>null</c> if no password is stored.
    /// </return>
    public static async Task<string?> GetUserPasswordAsync()
    {
        return await SecureStorage.GetAsync(ApiUserPassword);
    }

    /// <summary>
    /// Stores the user's password securely for future authentication.
    /// </summary>
    /// <param name="password">The password to store securely.</param>
    /// <return>
    /// A task that represents the asynchronous storage operation.
    /// </return>
    public static async Task SetUserPasswordAsync(string password)
    {
        await SecureStorage.SetAsync(ApiUserPassword, password);
    }

    /// <summary>
    /// Retrieves the stored authentication token from secure storage.
    /// </summary>
    /// <return>
    /// A task that returns the authentication token if one is stored; otherwise, null.
    /// </return>
    public static async Task<string?> GetAuthTokenAsync()
    {
        return await SecureStorage.GetAsync(AuthTokenKey);
    }

    /// <summary>
    /// Stores the authentication token securely for future authenticated requests.
    /// </summary>
    /// <param name="token">The authentication token to store securely.</param>
    /// <return>
    /// A task that represents the asynchronous storage operation.
    /// </return>
    public static async Task SetAuthTokenAsync(string token)
    {
        await SecureStorage.SetAsync(AuthTokenKey, token);
    }

    /// <summary>
    /// Removes the stored authentication token from secure storage.
    /// </summary>
    /// <return>
    /// A task that completes when the authentication token has been cleared.
    /// </return>
    public static async Task ClearAuthTokenAsync()
    {
        SecureStorage.Remove(AuthTokenKey);
    }

    /// <summary>
    /// Retrieves the saved AniList authentication token from secure storage.
    /// </summary>
    /// <return>
    /// A task that completes with the stored AniList token, or <c>null</c> if no token is stored.
    /// </return>
    public static async Task<string?> GetAniListTokenAsync()
    {
        return await SecureStorage.GetAsync(AniListTokenKey);
    }

    /// <summary>
    /// Stores the AniList access token securely for future authentication.
    /// </summary>
    /// <param name="token">The AniList access token to store securely.</param>
    /// <return>
    /// A task that represents the asynchronous storage operation.
    /// </return>
    public static async Task SetAniListTokenAsync(string token)
    {
        await SecureStorage.SetAsync(AniListTokenKey, token);
    }

    /// <summary>
    /// Removes the stored AniList authentication token from secure storage.
    /// </summary>
    /// <return>
    /// A task that completes when the AniList authentication token has been cleared.
    /// </return>
    public static async Task ClearAniListTokenAsync()
    {
        SecureStorage.Remove(AniListTokenKey);
    }

    /// <summary>
    /// Synchronous versions of the SecureStorage Calls
    /// </summary>
    public static class UI
    {
        public static string GetAniListToken()
        {
            var token = SecureStorage.GetAsync(AniListTokenKey).Result;
            
            if (token == null) return "";
            
            return token;
        }
        
        public static void SetAniListToken(string token)
        {
            SecureStorage.SetAsync(AniListTokenKey, token);
        }
        
        public static string GetPassword()
        {
            var pw = SecureStorage.GetAsync(ApiUserPassword).Result;
            
            if (pw == null) return "";

            return pw;
        }
        
        public static void SetPassword(string password)
        {
            SecureStorage.SetAsync(ApiUserPassword, password);
        }
    }
}