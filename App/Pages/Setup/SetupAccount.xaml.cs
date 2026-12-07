using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RakuHon;

public partial class SetupAccount
{
    public SetupAccount()
    {
        InitializeComponent();

        if (SettingsService.UserName != "")
        {
            Username.Text = SettingsService.UserName;
            Password.Text = SecStorage.UI.GetPassword();
            AuthButton.IsEnabled = true;
            AuthButton.Text = "Login";
        }

        int isRegistration = ApiClient.UI.RegistrationAllowed;
        
        if (isRegistration == 1) // New User
        {
            InviteInfo.IsVisible = true;
            InviteCode.IsVisible = true;
            InviteCode.IsEnabled = true;
            Password.ReturnType = ReturnType.Next;
            AuthButton.Text = "Login";
        }else if (isRegistration == 0) // First User
        {
            AuthButton.Text = "Register";
        }
        
        // Only login allowed.
        AuthButton.Text = "Login";
    }

    private void TryAuthenticate(object? sender, EventArgs e)
    {
        if (Password.Text.Length < 8 
            || Username.Text.Length < 3 
            || !AuthButton.IsEnabled) return;

        AuthButton.IsEnabled = false;
        Username.IsEnabled = false;
        Password.IsEnabled = false;
        bool inviteState = InviteCode.IsVisible;
        InviteCode.IsEnabled = false;
        if (CheckPassword(Password.Text))
        {
            if (Username.Text.Length < 3 || Username.Text.Length > 16)
            {
                Globals.RaiseError("Username must be 3-16 characters long.");
                goto Final;
            }
            if (InviteCode.IsVisible || InviteCode.Text.Length != 0 && InviteCode.Text.Length != 8)
            {
                Globals.RaiseError("Wrong invite code format.");
                goto Final;
            }
            
            bool result;
            if (AuthButton.Text == "Register")
            {
                
                if (InviteCode.Text.Length == 0)
                {
                    result = ApiClient.UI.Register(Username.Text, Password.Text);
                }
                else
                {
                    result = ApiClient.UI.Register(Username.Text, Password.Text, InviteCode.Text);
                }
                
                if (result)
                {
                    if (string.IsNullOrEmpty(SecStorage.UI.GetAniListToken()))
                        Shell.Current.GoToAsync("//mainmenu");
                        
                    Navigation.PushAsync(new SetupAniList());
                }
            }
            else
            {
                result = ApiClient.UI.LoginManually(Username.Text, Password.Text);
                
                if (result)
                {
                    if (!string.IsNullOrEmpty(SecStorage.UI.GetAniListToken()))
                        Shell.Current.GoToAsync("//mainmenu");
                    
                    Navigation.PushAsync(new SetupAniList());
                }
            }
        }
        else
        {
            Globals.RaiseError("Invalid password.");
        }
        Final:
        AuthButton.IsEnabled = true;
        Username.IsEnabled = true;
        Password.IsEnabled = true;
        InviteCode.IsEnabled = inviteState;
    }

    private void Password_OnCompleted(object? sender, EventArgs e)
    {
        if (Password.Text.Length < 8 
            || Username.Text.Length < 3 
            || InviteCode.IsVisible ||
            !AuthButton.IsEnabled) return;
        
        TryAuthenticate(sender, e);
    }
    
    private void Password_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        Password.Text = Password.Text.Replace(" ", "");
        if (Username.Text.Length < 3) return;
        AuthButton.IsEnabled = CheckPassword(Password.Text);
    }

    private void InviteCode_OnCompleted(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(Password.Text) 
            || string.IsNullOrEmpty(Username.Text) 
            || !AuthButton.IsEnabled) return;
        
        TryAuthenticate(sender, e);
    }
    
    private void InviteCode_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(InviteCode.Text))
        {
            AuthButton.Text = "Login";
            if (!string.IsNullOrEmpty(Password.Text) 
                && !string.IsNullOrEmpty(Username.Text) &&
                CheckPassword(Password.Text)) AuthButton.IsEnabled = true;
            return;    
        }
        
        InviteCode.Text = InviteCode.Text.ToUpper();
        AuthButton.Text = "Register";
        if (InviteCode.Text.Length != 8)
        {
            AuthButton.IsEnabled = false;
            return;
        }
 
        AuthButton.IsEnabled = true;
    }
    
    private bool CheckPassword(string password)
    {
        if (password.Any(char.IsWhiteSpace)) return false;
        if (password.Length < 8 || password.Length > 128) return false;
        if (!password.Any(c => !char.IsLetterOrDigit(c))) return false;
        if (!password.Any(c => !char.IsDigit(c))) return false;
        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower)) return false;
        
        return true;
    }
    
}