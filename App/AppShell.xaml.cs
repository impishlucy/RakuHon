namespace RakuHon;

public partial class AppShell
{
    private Border? _toast;
    private CancellationTokenSource? _toastCts;

    public AppShell()
    {
        InitializeComponent();
    
        Globals.Error += ShowErrorToast;

        if (string.IsNullOrEmpty(SettingsService.UserName)) 
        {
            if (string.IsNullOrEmpty(Database.UI.Username()))
            {
                // Either new user or severely broken data
                Globals.LogoutUser();
                LoadPage.ContentTemplate = new DataTemplate(typeof(SetupStyle));
            }
            // Repair Bugged App State
            SettingsService.UserName = Database.UI.Username();
        }
        
        if (SettingsService.Theme == AppTheme.Unspecified)
        {
            LoadPage.ContentTemplate = new DataTemplate(typeof(SetupStyle));
        }
        
        var api = ApiClient.UI.TestApi(SettingsService.ServerUrl);

        if (api != "OK")
        {
            // Offline but we have userdata, so start in Offlinemode
            LoadPage.ContentTemplate = new DataTemplate(typeof(Library));
        }

        // Logged in and authenticated, show library page
        ApiClient.UI.AutoLogin();
        
        if (!string.IsNullOrEmpty(SecStorage.UI.GetAniListToken()))
            AniListService.GetClient();
        
        LoadPage.ContentTemplate = new DataTemplate(typeof(Library));
    }
    
    private void ShowErrorToast(string message)
    {
        MainThread.BeginInvokeOnMainThread(async void () =>
        {
            try
            {
                await _toastCts?.CancelAsync()!;

                if (_toast is not null)
                    RemoveLogicalChild(_toast);

                _toastCts = new CancellationTokenSource();

                _toast = new Border
                {
                    Content = new Label
                    {
                        Text = message,
                        
                    }
                };

                _toast.GestureRecognizers.Add(new TapGestureRecognizer
                {
                    Command = new Command(() =>
                    {
                        _toastCts?.Cancel();
                        RemoveLogicalChild(_toast);
                        _toast = null;
                    })
                });

                AddLogicalChild(_toast);

                _toast.Opacity = 0;
                _toast.TranslationY = 30;

                await Task.WhenAll(
                    _toast.FadeToAsync(1, 150),
                    _toast.TranslateToAsync(0, 0, 150));

                try
                {
                    await Task.Delay(5000, _toastCts.Token);
                }
                catch
                {
                    return;
                }

                if (_toast is null)
                    return;

                await Task.WhenAll(
                    _toast.FadeToAsync(0, 150),
                    _toast.TranslateToAsync(0, 30, 150));

                RemoveLogicalChild(_toast);
                _toast = null;
            }
            catch
            {
                // ignored
            }
        });
    }
}