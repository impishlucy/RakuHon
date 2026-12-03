namespace RakuHon.Pages.Settings;

public static class UiSettings
{
    public static event Action? Changed;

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
    
}