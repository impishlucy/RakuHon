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
        SettingsService.UIChanged += ApplyTheme;
        
    }
    
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
    
    private void ApplyTheme()
    {
        UserAppTheme = SettingsService.Theme;
    }
}