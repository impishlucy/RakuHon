using System;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace RakuHon;

/// <summary>
/// Provides centralized access to application settings stored in persistent preferences.
/// </summary>
public static class SettingsService
{
    /// <summary>
    /// Occurs when one or more application settings have been changed.
    /// </summary>
    public static event Action? UIChanged;

    /// <summary>
    /// Gets or sets the application user interface theme stored in persistent preferences.
    /// </summary>
    public static AppTheme Theme
    {
        get => Enum.Parse<AppTheme>(Preferences.Get("ui_theme", nameof(AppTheme.Unspecified)), ignoreCase: true);
        set { Preferences.Set("ui_theme", value.ToString()); UIChanged?.Invoke(); }
    }
    
    /// <summary>
    /// Gets or sets the saved user name used for authentication and automatic sign-in.
    /// </summary>
    public static string UserName
    {
        get => Preferences.Get("username", "");
        set => Preferences.Set("username", value);
    }
    
    /// <summary>
    /// Gets or sets the saved user name used for authentication and automatic sign-in.
    /// </summary>
    public static int UserID
    {
        get => Preferences.Get("userid", -1);
        set => Preferences.Set("userid", value);
    }

    /// <summary>
    /// Gets or sets the number of chapters to keep in the local chapter cache.
    /// </summary>
    public static int ChapterSize
    {
        get => Preferences.Get("cache_size", 5);
        set => Preferences.Set("cache_size", value);
    }

    /// <summary>
    /// Gets or sets the base URL of the server used for API communication.
    /// </summary>
    public static string ServerUrl
    {
        get => Preferences.Get("server_url", "");
        set => Preferences.Set("server_url", value);
    }
    
    /// <summary>
    /// Gets or sets the last time the local Manga database was updated.
    /// </summary>
    public static DateTime MangaDatabaseLastUpdated
    {
        get => Preferences.Get("manga_time", DateTime.MinValue);
        set => Preferences.Set("manga_time", value);
    }
    
    /// <summary>
    /// Gets or sets the minimum time difference in minutes between when the local Manga database will get Updated.
    /// </summary>
    public static int MangaDatabaseUpdateInterval
    {
        get => Preferences.Get("manga_time", 60);
        set => Preferences.Set("manga_time", value);
    }
    
}