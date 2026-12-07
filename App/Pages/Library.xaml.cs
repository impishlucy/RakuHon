namespace RakuHon;

public partial class Library
{
    public Library()
    {
        InitializeComponent();
        if (SettingsService.Theme == AppTheme.Light)
        {
            CreateBackButton();
        }
    }

    void OnSettingsClicked(object? sender, EventArgs e)
    {
        // Change to the Settings
    }

    private void Button_OnClicked(object? sender, EventArgs e)
    {
        Globals.LogoutUser();
        Shell.Current.GoToAsync("//stylesetup");
    }
}