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

    private void Confirm(object? sender, EventArgs e)
    {
        Navigation.PushAsync(new SetupServer());
    }
}