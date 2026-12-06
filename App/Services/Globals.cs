global using AniObject = Kavita.AniListNet.Objects;
global using AniList = Kavita.AniListNet.Objects;
using RakuHon;

/// <summary>
/// Provides application-wide helpers for reporting messages, reporting errors, and clearing user session state.
/// </summary>
public static class Globals
{
    public static bool IsOnline { get; private set; }
    
    /// <summary>
    /// Occurs when an application-wide error message is reported.
    /// </summary>
    public static event Action<string>? Error;

    /// <summary>
    /// Occurs when the application's online connectivity state is reported.
    /// </summary>
    public static event Action<bool>? Online;
    
    /// <summary>
    /// Raises an application-wide error notification with the specified message.
    /// </summary>
    /// <param name="message">The error message to report.</param>
    public static void RaiseError(string message)
    {
        Error?.Invoke(message);
    }

    /// <summary>
    /// Raises an application-wide online status notification with the specified connectivity state.
    /// </summary>
    /// <param name="isOnline">The current online status to report.</param>
    public static void RaiseIsOnline(bool isOnline)
    {
        IsOnline = isOnline;
        Online?.Invoke(isOnline);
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