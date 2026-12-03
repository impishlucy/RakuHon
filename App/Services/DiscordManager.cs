using Discord.Sdk;

namespace RakuHon;

public static class DiscordManager
{
    static Client? _client;
    static AuthorizationCodeVerifier? _verifier;
    static bool _pumping;
    static bool _ready;

    public static bool Enabled
    {
        get => Preferences.Get("discord_enabled", false);
        set => Preferences.Set("discord_enabled", value);
    }

    public static bool IsReady => _ready;
    public static event Action? StateChanged;

    public static async Task StartAsync()
    {
        if (!Enabled) return;

        if (_client is null)
        {
            _client = new Client();
            _client.SetApplicationId(ulong.Parse(Secret.DiscordClientId));
            _client.SetStatusChangedCallback(OnStatus);
            _client.SetTokenExpirationCallback(() => _ = RefreshFromStoredAsync());
#if DEBUG
            _client.AddLogCallback((msg, sev) =>
                System.Diagnostics.Debug.WriteLine($"[Discord:{sev}] {msg}"), LoggingSeverity.Info);
#endif
            StartPump();
        }

        var client = _client;
        var access = await SecureStorage.Default.GetAsync("discord_access");
        var refresh = await SecureStorage.Default.GetAsync("discord_refresh");

        if (access is not null)
            client.UpdateToken(AuthorizationTokenType.Bearer, access, _ => client.Connect());
        else if (refresh is not null)
            await RefreshAsync(refresh);
    }

    public static Task<bool> LinkAsync()
    {
        var tcs = new TaskCompletionSource<bool>();
        var client = _client;
        if (client is null) { tcs.SetResult(false); return tcs.Task; }

        _verifier?.Dispose();
        _verifier = client.CreateAuthorizationCodeVerifier();
        var verifier = _verifier;

        var args = new AuthorizationArgs();
        args.SetClientId(ulong.Parse(Secret.DiscordClientId));
        args.SetScopes(Client.GetDefaultPresenceScopes());
        args.SetCodeChallenge(verifier.Challenge());

        client.Authorize(args, (result, code, redirectUri) =>
        {
            args.Dispose();
            if (!result.Successful())
            {
                verifier.Dispose();
                _verifier = null;
                tcs.TrySetResult(false);
                return;
            }

            client.GetToken(ulong.Parse(Secret.DiscordClientId), code, verifier.Verifier(), redirectUri,
                (r, accessToken, refreshToken, tokenType, expiresIn, scopes) =>
                {
                    verifier.Dispose();
                    _verifier = null;
                    if (!r.Successful()) { tcs.TrySetResult(false); return; }

                    _ = SecureStorage.Default.SetAsync("discord_access", accessToken);
                    _ = SecureStorage.Default.SetAsync("discord_refresh", refreshToken);
                    client.UpdateToken(tokenType, accessToken, _ =>
                    {
                        client.Connect();
                        tcs.TrySetResult(true);
                    });
                });
        });
        return tcs.Task;
    }

    static async Task RefreshFromStoredAsync()
    {
        var refresh = await SecureStorage.Default.GetAsync("discord_refresh");
        if (refresh is not null) await RefreshAsync(refresh);
    }

    static Task<bool> RefreshAsync(string refreshToken)
    {
        var tcs = new TaskCompletionSource<bool>();
        var client = _client;
        if (client is null) { tcs.SetResult(false); return tcs.Task; }

        client.RefreshToken(ulong.Parse(Secret.DiscordClientId), refreshToken,
            (r, accessToken, newRefresh, tokenType, expiresIn, scopes) =>
            {
                if (!r.Successful()) { tcs.TrySetResult(false); return; }
                _ = SecureStorage.Default.SetAsync("discord_access", accessToken);
                _ = SecureStorage.Default.SetAsync("discord_refresh", newRefresh);
                client.UpdateToken(tokenType, accessToken, _ => client.Connect());
                tcs.TrySetResult(true);
            });
        return tcs.Task;
    }

    public static void SetPresence(string details, string state, string? largeImage = null, string? largeText = null)
    {
        var client = _client;
        if (!Enabled || client is null) return;

        using var activity = new Activity();
        activity.SetType(ActivityTypes.Playing);
        activity.SetDetails(details);
        activity.SetState(state);

        if (largeImage is not null)
        {
            using var assets = new ActivityAssets();
            assets.SetLargeImage(largeImage);
            if (largeText is not null) assets.SetLargeText(largeText);
            activity.SetAssets(assets);
        }

        using var timestamps = new ActivityTimestamps();
        timestamps.SetStart((ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        activity.SetTimestamps(timestamps);

        client.UpdateRichPresence(activity, _ => { });
    }

    public static void ClearPresence() => _client?.ClearRichPresence();

    public static void Stop()
    {
        ClearPresence();
        _pumping = false;
        _ready = false;
        if (_client is not null)
        {
            _client.Disconnect();
            _client.Dispose();
            _client = null;
        }
        StateChanged?.Invoke();
    }

    static void OnStatus(Client.Status status, Client.Error error, int errorDetail)
    {
        _ready = status == Client.Status.Ready;
        StateChanged?.Invoke();
    }

    static void StartPump()
    {
        if (_pumping) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        _pumping = true;
        dispatcher.StartTimer(TimeSpan.FromMilliseconds(50), () =>
        {
            NativeMethods.Discord_RunCallbacks();
            return _pumping;
        });
    }
}