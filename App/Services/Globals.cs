global using AniObject = Kavita.AniListNet.Objects;
using RakuHon;
using SecureStorage = Microsoft.Maui.Storage.SecureStorage;

/// <summary>
/// Provides application-wide helpers for reporting messages, reporting errors, and clearing user session state.
/// </summary>
public static class Globals
{
    private static bool quitApp;

    /// <summary>
    /// Navigation history. Pushed on forward navigation, popped on go back.
    /// </summary>
    private static readonly Stack<AppPage> History = new();

    /// <summary>
    /// A reference to the current page.
    /// </summary>
    public static AppPage CurrentPage = new();

    /// <summary>
    /// Occurs when an application-wide error message is reported.
    /// </summary>
    public static event Action<string>? Error;

    /// <summary>
    /// Represents the current instance of the AppShell class.
    /// </summary>
    public static AppShell? currentAppShell;

    public static bool AppThemeChanged = false;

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
    public static void SetPage(AppPage page)
    {
        Log.Info($"Overriting Current Page to {page.GetType().Name}");
        ChangePage(page, true);
    }

    // For pages that should have a back button:
    public static void PushPage(AppPage page)
    {
        Log.Info($"Adding {page.GetType().Name} to Stack");
        ChangePage(page);
    }

    // Shell caches the realized page. Null it or the new template is ignored.

    public static void ChangePage(AppPage page, bool replace = false, bool goBack = false)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                if (goBack)
                {
                    if (History.Count > 0)
                    {
                        // Pop removes the entry we are returning to, so it cannot be visited twice.
                        page = History.Pop();
                        quitApp = false;
                    }
                    else
                    {
                        // Nothing left to go back to. Stay put, warn once, quit on the second attempt.
                        if (quitApp)
                        {
                            Application.Current?.Quit();
                            return;
                        }

                        page = CurrentPage;
                        quitApp = true;
                    }
                }
                else
                {
                    quitApp = false;

                    if (replace)
                    {
                        History.Clear();
                    }
                    else if (CurrentPage.GetType() != typeof(AppPage))
                    {
                        // Never record the bare placeholder page, it is not a real destination.
                        History.Push(CurrentPage);
                    }
                }

                Log.Info($"[ChangePage] Old Page {CurrentPage.GetType().Name} // New Page: {page.GetType().Name} // History {History.Count}");

                CurrentPage = page;

                currentAppShell?.Content.Content = page;

                if (replace)
                {
                    Log.Info($"[ChangePage] Replaced with {page.GetType().Name}");
                }
                
                if (quitApp)
                {
                    RaiseError("Go back again to quit.");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[ChangePage] FAILED: {ex}");
            }
        });
    }
    
    // Pulls a style out of Resources/Styles with type checking.
    public static Style? StyleFor(string key, Type target)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) != true || value is not Style style)
        {
            Log.Error($"[Library] Style '{key}' is missing or is not a Style.");
            return null;
        }

        if (!style.TargetType.IsAssignableFrom(target))
        {
            Log.Error($"[Library] Style '{key}' targets {style.TargetType.Name}, cannot apply to {target.Name}.");
            return null;
        }

        return style;
    }

    /// <summary>
    /// Logs out the current user by clearing authentication state, local files, secure storage, and application preferences.
    /// </summary>
    public static void LogoutUser()
    {
        Database.DeleteAllTablesAsync().GetAwaiter().GetResult();
        ApiClient.IsAuthenticated = false;
        History.Clear();
        quitApp = false;
        Storage.ClearAllFilesAsync();
        SecureStorage.RemoveAll();
        Preferences.Clear();
    }
}