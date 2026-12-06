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
        Navigation.PushAsync(new SetupUI());
    }
    
    private void DarkButtonClicked(object? sender, EventArgs e)
    {
        SettingsService.Theme = AppTheme.Dark;
        Navigation.PushAsync(new SetupUI());
    }
}