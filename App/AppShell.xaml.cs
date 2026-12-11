using Microsoft.Maui.Controls.Shapes;

namespace RakuHon;

public partial class AppShell
{
    private Border? _toast;
    private CancellationTokenSource? _toastCts;

    public ShellContent Content
    {
        get => LoadPage;
    }

    public AppShell()
    {
        InitializeComponent();

        if (Globals.currentAppShell is null)
        {
            Log.Error($"[Boot] Running AppShell code ONCE");
            Globals.currentAppShell = this;

            // Set up Routing.
            Routing.RegisterRoute(nameof(SetupAccount), typeof(SetupAccount));
            Routing.RegisterRoute(nameof(SetupAniList), typeof(SetupAniList));
            Routing.RegisterRoute(nameof(SetupServer), typeof(SetupServer));
            Routing.RegisterRoute(nameof(SetupStyle), typeof(SetupStyle));
            Routing.RegisterRoute(nameof(Library), typeof(Library));
            Routing.RegisterRoute(nameof(MangaDetails), typeof(MangaDetails));
            Routing.RegisterRoute(nameof(Settings), typeof(Settings));
            Routing.RegisterRoute(nameof(ModernReader), typeof(ModernReader));
            Routing.RegisterRoute(nameof(LightReader), typeof(LightReader));

            // Listen to Events.
            Globals.Error += ShowErrorToast;
            Loaded += OnLoaded;
        }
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
                    Globals.SetPage(new SetupStyle());
                    return;
                }

                SettingsService.UserName = dbUser.Username;
            }

            if (SettingsService.Theme == AppTheme.Unspecified)
            {
                Log.Info("[Boot] theme unspecified -> setup");
                Globals.RaiseError("Theme unspecified, please setup your theme.");
                Globals.SetPage(new SetupStyle());
                return;
            }

            if (string.IsNullOrWhiteSpace(SettingsService.ServerUrl))
            {
                Log.Info("[Boot] no server url -> setup");
                Globals.RaiseError("No server url set, please setup your server url.");
                Globals.SetPage(new SetupServer());
                return;
            }

            Globals.SetPage(new Library());
        }
        catch (Exception ex)
        {
            Log.Error($"[Boot] FAILED: {ex}");
            Application.Current?.Quit();
        }
    }

    private void ShowErrorToast(string message)
    {
        
        Log.Info($"[Boot] Showing error toast: {message}");
        MainThread.BeginInvokeOnMainThread(async void () =>
        {
            try
            {
                // was: await _toastCts?.CancelAsync()!  -> await null on first toast
                if (_toastCts is not null)
                    await _toastCts.CancelAsync();

                DetachToast();

                _toastCts = new CancellationTokenSource();
                
                int cornerradius = SettingsService.Theme == AppTheme.Dark ? 12 : 0;

                _toast = new Border
                {
                    Style = (Style)Application.Current!.Resources["ToastBorder"],
                    Content = new Label
                    {
                        Text = message,
                        Style = (Style)Application.Current!.Resources["ToastLabel"],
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
                _toast.TranslationY = 0;

                // Shell is not a layout — put the toast in the current page's overlay grid.
                if ( Globals.CurrentPage is not { } host)
                {
                    Log.Error($"[Boot] CurrentPage is {CurrentPage.Title} and not an AppPage");
                    return;
                }
                
                Log.Info($"[Boot] Adding toast to host");
                host.RootLayer.Children.Add(_toast);

                if (SettingsService.Theme == AppTheme.Dark)
                {
                    await Task.WhenAll(
                        _toast.FadeToAsync(1),
                        _toast.TranslateToAsync(0, -50));

                    try
                    {
                        await Task.Delay(3000, _toastCts.Token);
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[Boot] Error awaiting toast: {ex}");
                        return;
                    }

                    if (_toast is null)
                    {
                    
                        Log.Error($"[Boot] Toast is null after delay");
                        return;
                    }

                    await Task.WhenAll(
                        _toast.FadeToAsync(0, 150),
                        _toast.TranslateToAsync(0, 0, 150));
                }
                else
                {
                    _toast.Opacity = 1;
                    _toast.TranslationY = -50;
                    try
                    {
                        await Task.Delay(3000, _toastCts.Token);
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[Boot] Error awaiting toast: {ex}");
                        return;
                    }
                }
                
                Log.Info($"[Toast] post-fade opacity={_toast.Opacity} size={_toast.Width}x{_toast.Height}");
                
                DetachToast();
            }
            catch (Exception ex)
            {
                Log.Error($"[Boot] Error showing toast: {ex}");
            }
        });
    }

    // RemoveLogicalChild on Shell doesn't detach it from the page's grid.
    void DetachToast()
    {
        if (_toast is null) return;
        Log.Info($"[Boot] Removing toast from host");
        (_toast.Parent as Layout)?.Children.Remove(_toast);
        _toast = null;
    }
}