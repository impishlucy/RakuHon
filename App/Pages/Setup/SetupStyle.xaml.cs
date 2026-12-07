namespace RakuHon;

public partial class SetupStyle
{
    public SetupStyle()
    {
        InitializeComponent();
    }

    private void LightButtonClicked(object? sender, EventArgs e)
    {
        SettingsService.Theme = AppTheme.Light;
        GoToUISetup();
    }
    
    private void DarkButtonClicked(object? sender, EventArgs e)
    {
        SettingsService.Theme = AppTheme.Dark;
        GoToUISetup();
    }

    private async void GoToUISetup()
    {
        try
        {
            Log.Info("[SetupStyle] GoToUISetup start");
            DarkButton.IsEnabled = false;
            LightButton.IsEnabled = false;
            Globals.PushPage(typeof(SetupUI));
            Log.Info("[SetupStyle] GoToUISetup should've send user to SetupUI Page.");
        }
        catch (Exception ex)
        {
            Log.Error("[SetupStyle] LightButtonClicked: " + ex.Message);
            DarkButton.IsEnabled = false;
            LightButton.IsEnabled = false;
        }
    }
}