namespace RakuHon;

public partial class MainMenu
{
    public MainMenu()
    {
        InitializeComponent();
        if (AppContext.IsLight)
        {
            CreateBackButton();
        }
    }

    void OnSettingsClicked(object? sender, EventArgs e)
    {
        // Change to the SettingsPage
    }
}