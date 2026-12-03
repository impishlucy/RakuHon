namespace RakuHon;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        
        _ = InitializeAsync();
    }
    
    private async Task InitializeAsync()
    {
        // Load auth token
        var token = await SecureStorageService.GetAuthTokenAsync();
        if (token != null)
        {
            var apiClient = IPlatformApplication.Current!.Services.GetRequiredService<ApiClient>();
            apiClient.SetAuthToken(token);
        }
        
        // Apply theme
        var theme = await SettingsService.GetThemeAsync();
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