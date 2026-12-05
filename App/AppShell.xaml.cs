namespace RakuHon;

public partial class AppShell
{
    public AppShell()
    {
        InitializeComponent();

        if ( !ApiClient.HasSavedCredentialsAsync().Result )
        {
            ApiClient.LogoutUser();
            LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
        }
        else
        {
            if (Connectivity.NetworkAccess == NetworkAccess.Internet)
            {
                var login = ApiClient.TryAutoLoginAsync().GetAwaiter().GetResult();

                if (login is not null)
                {
                    if (login.Error != null && login.Error.Message.ToLower() == "invalid username or password")
                    {
                        // Authentication failed, logout and show setup page
                        ApiClient.LogoutUser();
                        LoadPage.ContentTemplate = new DataTemplate(typeof(SetupPage));
                    }
                }
            }
            else
            {
                AppContext.IsOffline = true;
            }
            
            LoadPage.ContentTemplate = new DataTemplate(typeof(MainMenu));
        }
    }
}