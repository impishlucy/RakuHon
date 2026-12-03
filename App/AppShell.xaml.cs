namespace RakuHon;

public partial class AppShell
{
    public AppShell()
    {
        InitializeComponent();

        if ( SettingsService.UserName == "")
        {
            ApiClient.LogoutUser();
            LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
        }
        else
        {
            var login = ApiClient.TryAutoLoginAsync().GetAwaiter().GetResult();

            if (!login.Success)
            {
                if (Connectivity.NetworkAccess == NetworkAccess.Internet)
                {
                    if (login.Error != null && login.Error.Code == 401)
                    {
                        ApiClient.LogoutUser();
                        LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
                    }
                    else
                    {
                        AppContext.IsOffline = true;
                    }
                }
                else
                {
                    AppContext.IsOffline = true;
                }
            }
            
            LoadPage.ContentTemplate = new DataTemplate(typeof(MainMenu));
        }
    }
}