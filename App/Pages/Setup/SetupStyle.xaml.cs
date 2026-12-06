namespace RakuHon;

public partial class SetupStyle
{
    public SetupStyle()
    {
        InitializeComponent();
    }

    private void LightButtonClicked(object? sender, EventArgs e)
    {
        if (!Globals.IsOnline)
        {
            Globals.RaiseError("The application is currently offline, for initial setup internet is required. Please connect to the internet and restart the app.");
            return;
        }
        SettingsService.Theme = AppTheme.Light;
        
    }
    
    private void DarkButtonClicked(object? sender, EventArgs e)
    {
        if (!Globals.IsOnline)
        {
            Globals.RaiseError("The application is currently offline, for initial setup internet is required. Please connect to the internet and restart the app.");
            return;
        }
        SettingsService.Theme = AppTheme.Dark;
        
    }
}