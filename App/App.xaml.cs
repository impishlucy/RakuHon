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
        var theme = SettingsService.Theme;
        UserAppTheme = theme;
        
        // Enforce cache limits
        _ = Task.Run(async () =>
        {
            await ChapterCache.EnforceCacheLimitAsync();
        });
    }
    
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}