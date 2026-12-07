using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RakuHon;

public partial class SetupServer
{
    public SetupServer()
    {
        InitializeComponent();

        if (SettingsService.ServerUrl != "")
        {
            ServerUrl.Text = SettingsService.ServerUrl;
        }
    }

    private void SaveAndTestServerURL(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(ServerUrl.Text))
        {
            Globals.RaiseError("Server URL cannot be empty.");
            return;
        }
        
        Regex UrlRegex = new(@"https?://", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        if (!UrlRegex.IsMatch(ServerUrl.Text))
        {
            Globals.RaiseError("Server URL must start with http (ip) or https (domain).");
        }
        
        if (Globals.IsHttps(ServerUrl.Text))
        {
            if (Connectivity.NetworkAccess != NetworkAccess.Internet)
            {
                Globals.RaiseError("Offline. Connect to the internet and retry.");
                return;
            }
        }
        else
        {
            if (Connectivity.NetworkAccess != NetworkAccess.Local || Connectivity.NetworkAccess != NetworkAccess.Internet)
            {
                Globals.RaiseError("Offline. Connect to the server's network and retry.");
                return;
            }
        }
        
        var result = ApiClient.UI.TestApi(ServerUrl.Text);
        
        if (result != "OK")
        {
            Globals.RaiseError(result);
            return;
        }
        
        SettingsService.ServerUrl = ServerUrl.Text;
        Navigation.PushAsync(new SetupAccount());
    }

    private void ManualSaveAndTestServerURL(object? sender, EventArgs e)
    {
        SaveAndTestServerURL(sender,e);
    }
}