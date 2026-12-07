namespace RakuHon;

// TODO: GO Trough all broken xaml.cs files and replace all .UI code with async/await inside a Task.Run

public partial class AppShell
{
    private Border? _toast;
    private CancellationTokenSource? _toastCts;

    public AppShell()
    {
        InitializeComponent();

        Globals.Error += ShowErrorToast;
        Loaded += OnLoaded;
    }

    void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        Task.Run(Boot);
    }

    void Boot()
    {
        if (string.IsNullOrEmpty(SettingsService.UserName))
        {
            if (string.IsNullOrEmpty(Database.UI.Username()))
            {
                // Either new user or severely broken data
                Globals.LogoutUser();
                SetPage(typeof(SetupStyle));
                return;
            }
            // Repair Bugged App State
            SettingsService.UserName = Database.UI.Username();
        }

        if (SettingsService.Theme == AppTheme.Unspecified)
        {
            SetPage(typeof(SetupStyle));
            return;
        }

        var api = ApiClient.UI.TestApi(SettingsService.ServerUrl);

        if (api != "OK")
        {
            // Offline but we have userdata, so start in Offlinemode
            SetPage(typeof(Library));
            return;
        }

        // Logged in and authenticated, show library page
        ApiClient.UI.AutoLogin();

        if (!string.IsNullOrEmpty(SecStorage.UI.GetAniListToken()))
            AniListService.GetClientAsync();

        SetPage(typeof(Library));
    }

    // Shell caches the realized page. Null it or the new template is ignored.
    void SetPage(Type pageType) => MainThread.BeginInvokeOnMainThread(() =>
    {
        LoadPage.Content = null;
        LoadPage.ContentTemplate = new DataTemplate(pageType);
    });

    private void ShowErrorToast(string message)
    {
        MainThread.BeginInvokeOnMainThread(async void () =>
        {
            try
            {
                // was: await _toastCts?.CancelAsync()!  -> await null on first toast
                if (_toastCts is not null)
                    await _toastCts.CancelAsync();

                DetachToast();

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
                        DetachToast();
                    })
                });

                _toast.Opacity = 0;
                _toast.TranslationY = 30;

                // Shell is not a layout — put the toast in the current page's overlay grid.
                if (CurrentPage is not AppPage host) return;
                host.RootLayer.Children.Add(_toast);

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

                DetachToast();
            }
            catch
            {
                // ignored
            }
        });
    }

    // RemoveLogicalChild on Shell doesn't detach it from the page's grid.
    void DetachToast()
    {
        if (_toast is null) return;
        (_toast.Parent as Layout)?.Children.Remove(_toast);
        _toast = null;
    }
}