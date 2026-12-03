namespace RakuHon.Pages.Settings;

public static class UiSettings
{
    public static event Action? Changed;

    public static AppTheme Theme
    {
        get => Enum.Parse<AppTheme>(Preferences.Default.Get("ui_theme", nameof(AppTheme.Unspecified)));
        set { Preferences.Set("ui_theme", value.ToString()); Changed?.Invoke(); }
    }

    public static bool ExtendBehindNotch
    {
        get => Preferences.Get("ui_extend_notch", true);
        set { Preferences.Set("ui_extend_notch", value); Changed?.Invoke(); }
    }

    public static bool SwipeBackGesture
    {
        get => Preferences.Get("ui_swipe_back", true);
        set { Preferences.Set("ui_swipe_back", value); Changed?.Invoke(); }
    }
}