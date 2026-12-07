global using AniObject = Kavita.AniListNet.Objects;
global using AniList = Kavita.AniListNet.Objects;
using RakuHon;
using SecureStorage = Microsoft.Maui.Storage.SecureStorage;

/// <summary>
/// Provides application-wide helpers for reporting messages, reporting errors, and clearing user session state.
/// </summary>
public static class Globals
{
    private static Type? _currentPage;
    private static bool wantClose;

    /// <summary>
    /// Occurs when an application-wide error message is reported.
    /// </summary>
    public static event Action<string>? Error;

    /// <summary>
    /// Represents the current instance of the AppShell class.
    /// </summary>
    public static AppShell currentAppShell;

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
    
        // Override the current page

        public static void SetPage(Type pageType)
    {
        var route = pageType.Name;
        ChangePage(pageType, true);
    }

    // For pages that should have a back button:

    public static void PushPage(Type pageType)
    {
        var route = pageType.Name;
        ChangePage(pageType);
    }

    // Shell caches the realized page. Null it or the new template is ignored.

    public static void ChangePage(Type pageType, bool replace = false, bool goBack = true)
    {
        if (goBack && _currentPage is not null)
        {
            pageType = _currentPage;
            _currentPage = null;
            wantClose = false;
        }
        else if (goBack && !wantClose && _currentPage is null)
        {
            // User maybe wants to close the app
            Globals.RaiseError("Go back twice to exit.");
            wantClose = true;
        }
        else if (goBack && wantClose && _currentPage is null)
        {
            // Try to close the App
            Application.Current?.Quit();
        }
        
        wantClose = false;
        
        Log.Info($"[ChangePage] Change to -> {pageType.Name}");

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                if (Activator.CreateInstance(pageType) is not Page page)
                {
                    Log.Error($"[ChangePage] {pageType.Name} is NOT a Page - Shell cannot render it");
                    return;
                }

                currentAppShell.LoadPage.Content = page;
                _currentPage = pageType;

                if (replace) _currentPage = null;
                
                Log.Info($"[ChangePage] Done -> {pageType.Name}");
            }
            catch (Exception ex)
            {
                Log.Error($"[ChangePage] FAILED: {ex}");
            }
        });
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