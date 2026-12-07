namespace RakuHon;

public partial class App
{
    public App()
    {
        InitializeComponent();
        InitializeAsync();
    }
    
    private void InitializeAsync()
    {
        // Apply theme
        Log.Info("[App] Start");
        var theme = SettingsService.Theme;
        UserAppTheme = theme;
        Log.Info("[App] Theme: " + theme);
    }
    
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}