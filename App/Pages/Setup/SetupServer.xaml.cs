using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Maui.Networking;

namespace RakuHon;

public partial class SetupServer
{
    public SetupServer()
    {
        InitializeComponent();
        
        Loaded += OnLoaded;
    }
    
    void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        
        if (SettingsService.ServerUrl != "")
        {
            ServerUrl.Text = SettingsService.ServerUrl;
        }
    }
    
    private async void SaveAndTestServerURL(object? sender, EventArgs e)
    {
        Log.Info($"[ServerUrl] raw='{ServerUrl.Text}'");
        TestURLButton.IsEnabled = false;
        if (string.IsNullOrEmpty(ServerUrl.Text))
        {
            Globals.RaiseError("Server URL cannot be empty.");
            TestURLButton.IsEnabled = true;
            return;
        }
        
        Regex UrlRegex = new(@"https?://", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        if (!UrlRegex.IsMatch(ServerUrl.Text))
        {
            Globals.RaiseError("Server URL must start with http (ip) or https (domain).");
            TestURLButton.IsEnabled = true;
            return;
        }
        
        if (Globals.IsHttps(ServerUrl.Text))
        {
            if (Connectivity.NetworkAccess is not NetworkAccess.Internet)
            {
                Globals.RaiseError("Offline. Connect to the internet and retry.");
                TestURLButton.IsEnabled = true;
                return;
            }
        }
        else
        {
            if (Connectivity.NetworkAccess is NetworkAccess.None or NetworkAccess.Unknown)
            {
                Globals.RaiseError("Offline. Connect to the server's network and retry.");
                TestURLButton.IsEnabled = true;
                return;
            }
        }

        try
        {
            var result = await ApiClient.TestApi(ServerUrl.Text);
        
            if (string.IsNullOrEmpty(result))
            {
                Globals.RaiseError(result);
                TestURLButton.IsEnabled = true;
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Error("[SetupServer] TestURL " + ex.Message);
            TestURLButton.IsEnabled = true;
            return;
        }
        
        SettingsService.ServerUrl = ServerUrl.Text;
        Globals.PushPage(new SetupAccount());
    }

    private void ManualSaveAndTestServerURL(object? sender, EventArgs e)
    {
        SaveAndTestServerURL(sender,e);
    }
}