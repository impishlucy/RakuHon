namespace RakuHon;

public static class SettingsService
{
    public static event Action? Changed;
    
    public static string UserName
    {
        get => Preferences.Get("username", "");
        set { Preferences.Set("username", value); Changed?.Invoke(); }
    }
    
    public static AppTheme Theme
    {
        get => Enum.Parse<AppTheme>(Preferences.Get("ui_theme", nameof(AppTheme.Light)));
        set { Preferences.Set("ui_theme", value.ToString().ToLower()); Changed?.Invoke(); }
    }
    
    public static bool ExtendBehindNotch
    {
        get => Preferences.Get("ui_extend_notch", true);
        set { Preferences.Set("ui_extend_notch", value); Changed?.Invoke(); }
    }
    
    public static bool AutoDownload
    {
        get => Preferences.Get("auto_download", false);
        set { Preferences.Set("auto_download", value); Changed?.Invoke(); }
    }
    
    public static int CacheSizeGb
    {
        get => Preferences.Get("cache_size_gb", 2);
        set { Preferences.Set("cache_size_gb", value); Changed?.Invoke(); }
    }

    public static string ServerUrl
    {
        get => Preferences.Get("server_url", "");
        set { Preferences.Set("server_url", value); Changed?.Invoke(); }
    }
    
}