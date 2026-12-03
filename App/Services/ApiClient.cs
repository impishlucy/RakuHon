using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RakuHon;

// USAGE:
//   var res = await ApiClient.GetLibraryAsync();
//   if (res.Error is not null) Show(res.Error.Message);   // res.Error.Code = HTTP status (0 = network/local)
//   else Use(res.Value);
//
// App.xaml.cs:        await ApiClient.Initialize();
// AppShell.xaml.cs:   if (!ApiClient.IsAuthenticated) { if (await ApiClient.HasSavedCredentialsAsync()) await ApiClient.TryAutoLoginAsync(); else -> setup }
public static class ApiClient
{
    // ASP.NET Core writes camelCase. Web = camelCase + case-insensitive.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static HttpClient? _http;

    public static bool IsAuthenticated { get; private set; }

    public static bool IsConfigured => !string.IsNullOrWhiteSpace(SettingsService.ServerUrl);

    /// <summary>Call at startup and again after the server URL changes in settings.</summary>
    public static async Task Initialize()
    {
        _http?.Dispose();
        _http = null;

        var url = SettingsService.ServerUrl;
        if (!string.IsNullOrWhiteSpace(url))
        {
            _http = new HttpClient
            {
                BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(30)
            };
        }

        var token = await SecureStorageService.GetAuthTokenAsync();
        IsAuthenticated = !string.IsNullOrEmpty(token);
    }

    // ── AUTH ─────────────────────────────────────────────────────────────────

    public static async Task<ApiResult<LoginResponse>> RegisterAsync(string username, string password)
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/register", new RegisterRequest(username, password), auth: false);

        if (result.Error is null && result.Value is not null)
            await SaveSessionAsync(username, password, result.Value.AccessToken);

        return result;
    }

    public static async Task<ApiResult<LoginResponse>> LoginAsync(string username, string password)
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/login", new LoginRequest(username, password), auth: false);

        if (result.Error is null && result.Value is not null)
            await SaveSessionAsync(username, password, result.Value.AccessToken);

        return result;
    }

    public static async Task<bool> HasSavedCredentialsAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecureStorageService.GetUserPasswordAsync();
        return !string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass);
    }

    /// <summary>Re-login with the stored username + password.</summary>
    public static async Task<ApiResult<LoginResponse>> TryAutoLoginAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecureStorageService.GetUserPasswordAsync();

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            return new ApiResult<LoginResponse>(default, new ApiError(0, "No saved credentials."));

        return await LoginAsync(user, pass);
    }

    public static void LogoutUser()
    {
        SecureStorage.RemoveAll();
        IsAuthenticated = false;
    }

    private static async Task SaveSessionAsync(string username, string password, string token)
    {
        SettingsService.UserName = username;
        await SecureStorageService.SetUserPasswordAsync(password);
        await SecureStorageService.SetAuthTokenAsync(token);
        IsAuthenticated = true;
    }

    // ── LIBRARY ──────────────────────────────────────────────────────────────

    /// <summary>GET /library — all Manga rows in the user's library.</summary>
    public static Task<ApiResult<List<Manga>>> GetLibraryAsync()
        => SendAsync<List<Manga>>(HttpMethod.Get, "library", null, auth: true);

    /// <summary>PATCH /library/{id}/progress — upsert. Adding to library = chapter 0 / page 0.</summary>
    public static Task<ApiResult<MessageResponse>> AddToLibraryAsync(int mangaId, AniObject.MediaEntryStatus status)
        => UpdateProgressAsync(mangaId, 0, 0, status);

    public static Task<ApiResult<MessageResponse>> UpdateProgressAsync(
        int mangaId,
        int currentChapter,
        int currentPage,
        AniObject.MediaEntryStatus status,
        int? score = null)
    {
        var request = new LibraryEntryRequest(mangaId, currentChapter, currentPage, status, score);
        return SendAsync<MessageResponse>(
            HttpMethod.Patch, $"library/{mangaId}/progress", request, auth: true);
    }

    // ── MANGA ────────────────────────────────────────────────────────────────

    public static Task<ApiResult<List<MangaDto>>> GetAllMangaAsync()
        => SendAsync<List<MangaDto>>(HttpMethod.Get, "manga", null, auth: true);

    public static Task<ApiResult<MangaDto>> GetMangaAsync(int id)
        => SendAsync<MangaDto>(HttpMethod.Get, $"manga/{id}", null, auth: true);

    public static Task<ApiResult<List<ChapterDto>>> GetChaptersAsync(int mangaId)
        => SendAsync<List<ChapterDto>>(HttpMethod.Get, $"manga/{mangaId}/chapters", null, auth: true);

    /// <summary>GET /manga/{id}/file/{chapter} — streams the .cbz to CacheDirectory. Value = local path.</summary>
    public static async Task<ApiResult<string>> DownloadChapterAsync(
        int mangaId, int chapter, IProgress<double>? progress = null)
    {
        if (_http is null)
            return new ApiResult<string>(default, new ApiError(0, "No server configured."));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"manga/{mangaId}/file/{chapter}");
            await ApplyAuthAsync(request);

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                await SecureStorageService.ClearAuthTokenAsync();
                IsAuthenticated = false;

                var raw401 = await response.Content.ReadAsStringAsync();
                ApiResult<string>? parsed401 = null;
                try { parsed401 = JsonSerializer.Deserialize<ApiResult<string>>(raw401, Json); }
                catch { }

                return new ApiResult<string>(default, parsed401?.Error ?? new ApiError(401, "Session expired."));
            }

            if (!response.IsSuccessStatusCode)
            {
                var rawError = await response.Content.ReadAsStringAsync();
                ApiResult<string>? parsedError = null;
                try { parsedError = JsonSerializer.Deserialize<ApiResult<string>>(rawError, Json); }
                catch { }

                var error = parsedError?.Error;
                if (error is null || string.IsNullOrWhiteSpace(error.Message))
                    error = new ApiError((int)response.StatusCode, $"Download failed ({(int)response.StatusCode})");

                return new ApiResult<string>(default, error);
            }

            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            var localPath = Path.Combine(FileSystem.CacheDirectory, $"manga_{mangaId}_chapter_{chapter}.cbz");

            using var contentStream = await response.Content.ReadAsStreamAsync();
            using var fileStream = File.Create(localPath);

            var buffer = new byte[8192];
            var totalRead = 0L;
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                totalRead += bytesRead;

                if (totalBytes > 0)
                    progress?.Report((double)totalRead / totalBytes);
            }

            return new ApiResult<string>(localPath);
        }
        catch (Exception ex)
        {
            return new ApiResult<string>(default, new ApiError(0, ex.Message));
        }
    }

    // ── CORE ─────────────────────────────────────────────────────────────────

    private static async Task ApplyAuthAsync(HttpRequestMessage request)
    {
        var token = await SecureStorageService.GetAuthTokenAsync();
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string endpoint, object? body, bool auth)
    {
        if (_http is null)
            return new ApiResult<T>(default, new ApiError(0, "No server configured."));

        try
        {
            using var request = new HttpRequestMessage(method, endpoint);

            if (body is not null)
                request.Content = JsonContent.Create(body, options: Json);

            if (auth)
                await ApplyAuthAsync(request);

            using var response = await _http.SendAsync(request);

            // Every endpoint now answers with an ApiResult<T> envelope, success or failure.
            var raw = await response.Content.ReadAsStringAsync();
            ApiResult<T>? parsed = null;
            try { parsed = JsonSerializer.Deserialize<ApiResult<T>>(raw, Json); }
            catch { }

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                if (auth)
                {
                    await SecureStorageService.ClearAuthTokenAsync();
                    IsAuthenticated = false;
                }

                return new ApiResult<T>(default,
                    parsed?.Error ?? new ApiError(401, "Invalid credentials or session expired."));
            }

            if (!response.IsSuccessStatusCode)
            {
                var message = parsed?.Error?.Message;
                if (string.IsNullOrWhiteSpace(message))
                    message = raw;
                if (string.IsNullOrWhiteSpace(message))
                    message = $"Request failed ({(int)response.StatusCode})";

                var code = parsed?.Error?.Code ?? (int)response.StatusCode;
                return new ApiResult<T>(default, new ApiError(code, message));
            }

            if (parsed is null)
                return new ApiResult<T>(default,
                    new ApiError((int)response.StatusCode, "Empty or invalid response from server."));

            return parsed;
        }
        catch (Exception ex)
        {
            return new ApiResult<T>(default, new ApiError(0, ex.Message));
        }
    }
}