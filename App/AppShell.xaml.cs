namespace RakuHon;

public partial class AppShell
{
    public AppShell()
    {
        InitializeComponent();

        if (Preferences.Get("username", "") == "")
        {
            LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
        }
        else
        {
            LoadPage.ContentTemplate = new DataTemplate(typeof(MainMenu));
        }
    }
}