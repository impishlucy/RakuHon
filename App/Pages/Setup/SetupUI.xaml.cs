namespace RakuHon;

public partial class SetupUI
{
    public SetupUI()
    {
        InitializeComponent();
        Notch.IsToggled = SettingsService.ExtendBehindNotch;
        SwipeBack.IsToggled = SettingsService.AllowSwipeBack;
    }

    private void ExtendBehindNotch(object? sender, ToggledEventArgs e)
    {
        SettingsService.ExtendBehindNotch = Notch.IsToggled;
    }

    private void AllowSwipeBack(object? sender, ToggledEventArgs e)
    {
        SettingsService.AllowSwipeBack = SwipeBack.IsToggled;
    }

    private async void Confirm(object? sender, EventArgs e)
    {
        try
        {
            ConfirmButton.IsEnabled = false;
            Globals.PushPage(typeof(SetupServer));
        }
        catch (Exception ex)
        {
            Log.Error("[SetupUI] Confirm " + ex.Message);
            ConfirmButton.IsEnabled = false;
        }
    }
}