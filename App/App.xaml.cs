using RakuHon.Pages.Settings;

namespace RakuHon;

public partial class App
{
    public App()
    {
        InitializeComponent();
        UserAppTheme = UiSettings.Theme;
        UiSettings.Changed += OnUiSettingsChanged;
        RequestedThemeChanged += (_, _) => ApplyAndroidChrome();
    }

    void OnUiSettingsChanged()
    {
        UserAppTheme = UiSettings.Theme;
        ApplyAndroidChrome();
    }

    static void ApplyAndroidChrome()
    {
#if ANDROID
        if (Platform.CurrentActivity is { } activity)
            MainThread.BeginInvokeOnMainThread(() => EdgeToEdge.Apply(activity));
#endif
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
        return window;
    }
}