using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace RakuHon;

public partial class SetupAccount
{
    int isRegistration;
    
    public SetupAccount()
    {
        InitializeComponent();
        
        Loaded += OnLoaded;
    }
    
    async void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        
        try
        {
            await Boot();
        }
        catch (Exception ex)
        {
            Log.Error("[SetupAccount] Boot failed: " + ex.Message);
        }
    }
    
    async Task Boot()
    {
        try
        {
            if (SettingsService.UserName != "")
            {
                Username.Text = SettingsService.UserName;
                Password.Text = await SecStorage.GetUserPasswordAsync();
                AuthButton.Text = "Login";
            }

            isRegistration = await ApiClient.RegistrationAllowedAsync();
            
            Log.Info($"[SetupAccount] Registration allowed: {isRegistration}");
        
            if (isRegistration == 1) // New User
            {
                InviteInfo.IsVisible = true;
                InviteCode.IsVisible = true;
                InviteCode.IsEnabled = true;
                Password.ReturnType = ReturnType.Next;
                AuthButton.Text = "Login";
                return;
            }
            
            if (isRegistration == 0) // First User
            {
                AuthButton.Text = "Register";
                return;
            }
        
            // Only login allowed.
            AuthButton.Text = "Login";
        }
        catch (Exception ex)
        {
            Log.Error($"[SetupAccount] Boot: {ex}");
        }

    }

    async void TryAuthenticate(object? sender, EventArgs e)
    {
        Log.Info("[SetupAccount] TryAuthenticate");
        
        if (string.IsNullOrEmpty(Password.Text)
            || string.IsNullOrEmpty(Username.Text) 
            || Password.Text.Length < 8 
            || Username.Text.Length < 3)
        {
            Log.Info("[SetupAccount] TryAuthenticate failed");
            return;
        }
        
        Log.Info("[SetupAccount] TryAuthenticate start");

        AuthButton.IsEnabled = false;
        Username.IsEnabled = false;
        Password.IsEnabled = false;
        bool inviteState = isRegistration == 1;
        InviteCode.IsEnabled = false;

        try
        {
            if (CheckPassword(Password.Text))
            {
                if (AuthButton.Text == "Register")
                {
                    Log.Info("[SetupAccount] Registering");
                    bool result;
                    if (!inviteState)
                    {
                        Log.Info("[SetupAccount] Registering without invite code");
                        result = await ApiClient.RegisterAsync(Username.Text, Password.Text);
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(InviteCode.Text) || InviteCode.Text.Length != 8)
                        {
                            Globals.RaiseError("Wrong invite code format.");
                            goto Final;
                        }
                        Log.Info("[SetupAccount] Registering with invite code");
                        result = await ApiClient.RegisterAsync(Username.Text, Password.Text, InviteCode.Text);
                    }
                
                    if (result)
                    {
                        Log.Info("[SetupAccount] Registration successful");
                        var aniListToken = await SecStorage.GetAniListTokenAsync();
                        if (string.IsNullOrEmpty(aniListToken))
                            Globals.SetPage(new Library());
                        
                        Globals.PushPage(new SetupAniList());
                    }
                    else
                    {
                        Log.Info("[SetupAccount] Registration failed");
                    }
                }
                else
                {
                    Log.Info("[SetupAccount] Logging in");
                    var result = await ApiClient.LoginAsync(Username.Text, Password.Text);
                
                    if (result.Value != null)
                    {
                        Log.Info("[SetupAccount] Login successful");
                        var aniListToken = await SecStorage.GetAniListTokenAsync();
                        if (!string.IsNullOrEmpty(aniListToken))
                            Globals.SetPage(new Library());
                    
                        Globals.PushPage(new SetupAniList());
                    }
                    else
                    {
                        Log.Info("[SetupAccount] Login failed");
                    }
                }
            }
            else
            {
                Globals.RaiseError("Invalid password.");
            }
        }
        catch (Exception ex)
        {
            Log.Error("[SetupAccount] Authenticate " + ex.Message + ex.StackTrace);
        }

        Final:
        AuthButton.IsEnabled = true;
        Username.IsEnabled = true;
        Password.IsEnabled = true;
        InviteCode.IsEnabled = inviteState;
    }

    private void Password_OnCompleted(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(Password.Text)
            || string.IsNullOrEmpty(Username.Text)
            || Password.Text.Length < 8 
            || Username.Text.Length < 3 
            || InviteCode.IsVisible) return;
        
        TryAuthenticate(sender, e);
    }

    private void InviteCode_OnCompleted(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(Password.Text) 
            || CheckPassword(Password.Text) 
            || string.IsNullOrEmpty(Username.Text) 
            || string.IsNullOrEmpty(InviteCode.Text)) return;
        
        TryAuthenticate(sender, e);
    }
    
    private void InviteCode_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(InviteCode.Text))
        {
            AuthButton.Text = "Login";
            return;    
        }
        
        InviteCode.Text = InviteCode.Text.ToUpper();
        AuthButton.Text = "Register";
    }
    
    private bool CheckPassword(string password)
    {
        Log.Info($"[SetupAccount] Checking password.");
        
        if (string.IsNullOrEmpty(password))
        {
            Log.Info($"[SetupAccount] Password is empty.");
            return false;
        }
        
        if (password.Any(char.IsWhiteSpace))
        {
            Log.Info($"[SetupAccount] Password contains whitespace.");
            Globals.RaiseError("Password cannot contain whitespace.");
            return false;
        }
        if (password.Length < 8 || password.Length > 128) 
        {
            Log.Info($"[SetupAccount] Password length is invalid.");
            return false;
        }
        
        Log.Info($"[SetupAccount] Password is valid.");
        
        return true;
    }

    private void ChangeLoginRegister(object? sender, EventArgs e)
    {
        AuthButton.Text = AuthButton.Text == "Login" ? "Register" : "Login";
    }
}