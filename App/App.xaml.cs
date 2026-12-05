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
    }
    
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}