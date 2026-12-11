using System.Threading.Tasks;
using Microsoft.Maui.Storage;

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
    public static async Task<string> GetUserPasswordAsync()
    {
        var pw = await SecureStorage.GetAsync(ApiUserPassword);
        return pw ?? "";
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
    public static async Task<string> GetAuthTokenAsync()
    {
        var token = await SecureStorage.GetAsync(AuthTokenKey);
        return token ?? "";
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
    public static async Task<string> GetAniListTokenAsync()
    {
        var token = await SecureStorage.GetAsync(AniListTokenKey);
        return token ?? "";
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
}