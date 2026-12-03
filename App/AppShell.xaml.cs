namespace RakuHon;

public partial class AppShell
{
    public AppShell()
    {
        InitializeComponent();

        // Not viable, replace with Database thing.
        AppContext.UserName = Preferences.Get("username", "");

        if ( AppContext.UserName == "")
        {
            
            LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
        }
        else
        {
            LoadPage.ContentTemplate = new DataTemplate(typeof(MainMenu));
        }
    }
}