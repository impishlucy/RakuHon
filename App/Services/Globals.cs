global using AniObject = Kavita.AniListNet.Objects;
global using AniList = Kavita.AniListNet.Objects;
using RakuHon;
using SecureStorage = Microsoft.Maui.Storage.SecureStorage;

/// <summary>
/// Provides application-wide helpers for reporting messages, reporting errors, and clearing user session state.
/// </summary>
public static class Globals
{
    /// <summary>
    /// Occurs when an application-wide error message is reported.
    /// </summary>
    public static event Action<string>? Error;
    
    /// <summary>
    /// Raises an application-wide error notification with the specified message.
    /// </summary>
    /// <param name="message">The error message to report.</param>
    public static void RaiseError(string message)
    {
        Error?.Invoke(message);
    }
    
    /// <summary>
    /// True if the URL uses https. Falls back to the saved ServerUrl when no value is passed.
    /// False for http, a missing scheme, or an unparseable/empty value.
    /// </summary>
    public static bool IsHttps(string? url = "")
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            url = SettingsService.ServerUrl;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && uri.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>
    /// Logs out the current user by clearing authentication state, local files, secure storage, and application preferences.
    /// </summary>
    public static void LogoutUser()
    {
        ApiClient.IsAuthenticated = false;
        Storage.ClearAllFilesAsync();
        SecureStorage.RemoveAll();
        Preferences.Clear();
    }
}