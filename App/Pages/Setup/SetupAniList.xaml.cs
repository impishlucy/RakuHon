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
        
        Loaded += OnLoaded;
    }
    
    void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        Task.Run(Boot);
    }

    async Task Boot()
    {
        try
        {
            if (Connectivity.NetworkAccess is NetworkAccess.Internet)
            {
                var token = await SecStorage.GetAniListTokenAsync();
                if (!string.IsNullOrEmpty(token))
                {
                    var client = await AniListService.GetClientAsync();
                    if (client != null && client.IsAuthenticated)
                    {
                        Globals.RaiseError("AniList is already authenticated, skipping setup.");
                        Globals.SetPage(typeof(Library));
                    }
                    Globals.RaiseError("AniList authentication expired, you need to log in again.");
                    await SecStorage.SetAniListTokenAsync("");
                }
            }
            else
            {
                Globals.RaiseError("AniList is not available while offline, skipping setup.");
                Globals.SetPage(typeof(Library));
            }
        }
        catch (Exception ex)
        {
            Log.Error("[SetupAniList] Boot " + ex.Message);
        }

    }

    private async void TryAniListLogin(object? sender, EventArgs e)
    {
        Login.IsEnabled = false;
        SkipLogin.IsEnabled = false;

        try
        {
            bool success = await AniListAuth.NewLogin();
            if (success)
            {
                Globals.SetPage(typeof(Library));
            }

        }
        catch (Exception ex)
        {
            Log.Error("[SetupAniList] Login " + ex.Message);
            Login.IsEnabled = true;
            SkipLogin.IsEnabled = true;
            return;
        }
        
        Login.IsEnabled = true;
        SkipLogin.IsEnabled = true;
    }

    private async void Skip(object? sender, EventArgs e)
    {
        try
        {
            Globals.SetPage(typeof(Library));
        }
        catch (Exception ex)
        {
            Log.Error("[SetupAniList] Skip " + ex.Message);
        }
        
    }
}