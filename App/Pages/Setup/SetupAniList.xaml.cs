using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RakuHon;

public partial class SetupAniList
{
    public SetupAniList()
    {
        InitializeComponent();

        if (Connectivity.NetworkAccess == NetworkAccess.Internet)
        {
            if (!string.IsNullOrEmpty(SecStorage.UI.GetAniListToken()))
            {
                var client = AniListService.GetClientAsync();
                if (client != null && client.IsAuthenticated)
                {
                    Globals.RaiseError("AniList is already authenticated, skipping setup.");
                    Shell.Current.GoToAsync("//mainmenu");
                }
                Globals.RaiseError("AniList authentication expired, you need to log in again.");
                SecStorage.UI.SetAniListToken("");
            }
        }
        else
        {
            Globals.RaiseError("AniList is not available while offline, skipping setup.");
            Shell.Current.GoToAsync("//mainmenu");
        }
    }

    private void TryAniListLogin(object? sender, EventArgs e)
    {
        Login.IsEnabled = false;
        SkipLogin.IsEnabled = false;
        
        bool success = AniListAuth.NewLogin();
        if (success)
        {
            Shell.Current.GoToAsync("//mainmenu");
        }
        
        Login.IsEnabled = true;
        SkipLogin.IsEnabled = true;
    }

    private void Skip(object? sender, EventArgs e)
    {
        Shell.Current.GoToAsync("//mainmenu");
    }
}