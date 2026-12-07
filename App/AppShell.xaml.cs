
using System.Diagnostics;

namespace RakuHon;

public partial class AppShell
{
    private Border? _toast;
    private CancellationTokenSource? _toastCts;

    public AppShell()
    {
        InitializeComponent();

        Globals.currentAppShell = this;
        
        // Set up Routing.
        Routing.RegisterRoute(nameof(SetupAccount), typeof(SetupAccount));
        Routing.RegisterRoute(nameof(SetupAniList), typeof(SetupAniList));
        Routing.RegisterRoute(nameof(SetupServer), typeof(SetupServer));
        Routing.RegisterRoute(nameof(SetupStyle), typeof(SetupStyle));
        Routing.RegisterRoute(nameof(SetupUI), typeof(SetupUI));
        Routing.RegisterRoute(nameof(Library), typeof(Library));
        Routing.RegisterRoute(nameof(MangaDetails), typeof(MangaDetails));
        Routing.RegisterRoute(nameof(Settings), typeof(Settings));
        Routing.RegisterRoute(nameof(ModernReader), typeof(ModernReader));
        Routing.RegisterRoute(nameof(LightReader), typeof(LightReader));
        
        // Listen to Events.
        Globals.Error += ShowErrorToast;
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
            Log.Info("[Boot] App start");

            if (string.IsNullOrEmpty(SettingsService.UserName))
            {
                Log.Info("[Boot] opening db");
                var db = await Database.GetConnectionAsync();
                var dbUser = await db.Table<User>().FirstOrDefaultAsync();
                Log.Info($"[Boot] dbUser = {(dbUser is null ? "null" : dbUser.Username)}");

                if (dbUser is null || string.IsNullOrEmpty(dbUser.Username))
                {
                    Log.Info("[Boot] no user -> logout + setup");
                    Globals.LogoutUser();
                    Globals.SetPage(typeof(SetupStyle));
                    return;
                }

                SettingsService.UserName = dbUser.Username;
            }

            if (SettingsService.Theme == AppTheme.Unspecified)
            {
                Log.Info("[Boot] theme unspecified -> setup");
                Globals.SetPage(typeof(SetupStyle));
                return;
            }

            if (string.IsNullOrWhiteSpace(SettingsService.ServerUrl))
            {
                Log.Info("[Boot] no server url -> setup");
                Globals.SetPage(typeof(SetupStyle));
                return;
            }

            Log.Info("[Boot] testing api");
            var api = await ApiClient.TestApi(SettingsService.ServerUrl);
            Log.Info($"[Boot] api = {api}");

            if (api != "OK")
            {
                Globals.SetPage(typeof(Library));
                return;
            }

            await ApiClient.TryAutoLoginAsync();

            var anilistToken = await SecStorage.GetAniListTokenAsync();
            if (!string.IsNullOrEmpty(anilistToken))
                await AniListService.GetClientAsync();

            Globals.SetPage(typeof(Library));
        }
        catch (Exception ex)
        {
            Log.Error($"[Boot] FAILED: {ex}");
            Application.Current?.Quit();
        }
    }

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