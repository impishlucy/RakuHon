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

    // User endpoints

    public static async Task<bool> RegisterAsync(string username, string password)
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/register", new RegisterRequest(username, password), auth: false);

        if (result.Error is not null)
        {
            Globals.RaiseError(result.Error.Message);
            return false;
        }

        if (result.Value is null)
        {
            Globals.RaiseError("Registration API returned null.");
            return false;
        }

        await SaveSessionAsync(username, password, result.Value.AccessToken);

        return true;
    }

    public static async Task<ApiResult<LoginResponse>?> LoginAsync(string username, string password)
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/login", new LoginRequest(username, password), auth: false);

        if (result.Error is not null)
        {
            Globals.RaiseError(result.Error.Message);
            return null;
        }

        if (result.Value is null)
        {
            Globals.RaiseError("Login API returned null.");
            return null;
        }
        
        await SaveSessionAsync(username, password, result.Value.AccessToken);

        return result;
    }
    
    public static async Task<bool> DeleteAccountAsync(string username, string password)
    {
        var result = await SendAsync<bool>(
            HttpMethod.Delete, "delete", null, auth: false);

        if (result.Error is not null)
        {
            Globals.RaiseError(result.Error.Message);
            return false;
        }
        
        LogoutUser();

        return true;
    }

    public static async Task<bool> HasSavedCredentialsAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecureStorageService.GetUserPasswordAsync();
        return !string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass);
    }

    /// <summary>Re-login with the stored username + password.</summary>
    public static async Task<ApiResult<LoginResponse>?> TryAutoLoginAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecureStorageService.GetUserPasswordAsync();
        
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            await SecureStorageService.ClearAuthTokenAsync();
            IsAuthenticated = false;
            Globals.RaiseError("No saved credentials.");
            return null;
        }

        var login = await LoginAsync(user, pass);
        
        if (login is null)
        {
            Globals.RaiseError("API failed.");
            return null;
        }
        
        if (login.Error is not null)
        {
            Globals.RaiseError(login.Error.Message);
            return null;
        }
        
        if (login.Value is null)
        {
            Globals.RaiseError("Login API returned null.");
            return null;
        }
        
        await SaveSessionAsync(user, pass, login.Value.AccessToken);
        return login;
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

    // Library endpoints

    /// <summary>GET /library — all Mangas in the library.</summary>
    public static Task<ApiResult<List<Manga>>> GetLibraryAsync()
        => SendAsync<List<Manga>>(HttpMethod.Get, "library", null, auth: true);
    
    /// <summary>GET /library/entries — all Manga Entries from the user.</summary>
    public static Task<ApiResult<List<LibraryEntry>>> GetLibraryEntriesAsync()
        => SendAsync<List<LibraryEntry>>(HttpMethod.Get, "library/entries", null, auth: true);
    
    /// <summary>PATCH /library/rescan — rescan the library files and update Metadata.</summary>
    public static Task<ApiResult<bool>> RescanLibrary()
        => SendAsync<bool>(HttpMethod.Patch, "library/rescan", null, auth: true);
    
    // Manga endpoints
    
    public static Task<ApiResult<MessageResponse>> UpdateProgressAsync(
        int mangaId,
        int currentChapter,
        int currentPage,
        AniObject.MediaEntryStatus status,
        int? score = null)
    {
        var request = new LibraryEntryRequest(currentChapter, currentPage, status, score);
        return SendAsync<MessageResponse>(
            HttpMethod.Patch, $"manga/progress/{mangaId}", request, auth: true);
    }
    
    public static Task<ApiResult<Manga>> GetMangaAsync(int id)
        => SendAsync<Manga>(HttpMethod.Get, $"manga/{id}", null, auth: true);
    
    /// <summary>GET /manga/{id}/file/{chapter} — downloads the .cbz to CacheDirectory. Value = local path.</summary>
    public static async Task<ApiResult<string>?> DownloadChapterAsync(
        int mangaId, int chapter)
    {
        if (_http is null)
        {
            Globals.RaiseError("No server configured.");
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"manga/{mangaId}/file/{chapter}");
            await ApplyAuthAsync(request);

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            ApiResult<string>? result;
            
            var rawResponse = await response.Content.ReadAsStringAsync();
            try
            {
                result = JsonSerializer.Deserialize<ApiResult<string>>(rawResponse, Json); 
            }
            catch (Exception ex )
            {
                Globals.RaiseError("[Internal / DownloadApi] Json Deserialization failed: " + ex.Message);
                return null;
            }
            
            if (result is null)
            {
                Globals.RaiseError("[Internal / DownloadApi] Download returned empty response...");
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                if (result.Error is null)
                {
                    Globals.RaiseError("[Internal] Download API failed: " + response.StatusCode);
                    return null;
                }

                var error = result.Error;
                if (string.IsNullOrWhiteSpace(error.Message))
                {
                    Globals.RaiseError("[Internal] Download API failed: " + response.StatusCode);
                    return null;
                }
                    
                Globals.RaiseError($"Download failed: {error.Message}");
                return null;
            }
            
            var downloadPath = Path.Combine(FileSystem.CacheDirectory, $"manga_{mangaId}_chapter_{chapter}.cbz");

            using var contentStream = await response.Content.ReadAsStreamAsync();
            using var fileStream = File.Create(downloadPath);

            var buffer = new byte[8192];
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
            }
            
            return new ApiResult<string>(downloadPath);
        }
        catch (Exception ex)
        {
            Globals.RaiseError($"Download failed ({ex.Message})");
        }

        return null;
    }

    // Internals

    private static async Task ApplyAuthAsync(HttpRequestMessage request)
    {
        var token = await SecureStorageService.GetAuthTokenAsync();
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string endpoint, object? body, bool auth)
    {
        if (_http is null)
            return new ApiResult<T>(default, new ApiError("No server configured."));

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
            ApiResult<T>? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<ApiResult<T>>(raw, Json);
            }
            catch (Exception ex)
            {
                return new ApiResult<T>(default, new ApiError("[Internal] Json Deserialization failed: " + ex.Message));
            }
            
            if (parsed is null)
            {
                return new ApiResult<T>(default, new ApiError("[Internal] Json Deserialization failed (response null)"));
            }

            if (response.IsSuccessStatusCode)
            {
                // Edgecase handling
                if (parsed.Error != null && !string.IsNullOrEmpty(parsed.Error.Message))
                    Globals.RaiseError("[WARN] Api Status OK, but error present: " + parsed.Error.Message);
                
                // Everything is as expected, return the parsed result.
                return parsed;
            }
            
            if (!response.IsSuccessStatusCode)
            {
                // Edgecase handling
                // API error, but also no error message in the response.
                if (parsed.Error == null || string.IsNullOrEmpty(parsed.Error.Message))
                {
                    if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    {
                        if (auth)
                        {
                            await SecureStorageService.ClearAuthTokenAsync();
                            IsAuthenticated = false;
                        }
                        return new ApiResult<T>(default, new ApiError("Invalid credentials or session expired."));
                    }
                
                    return new ApiResult<T>(default, new ApiError(response.StatusCode.ToString()));
                }
                
                // Display the error message.
                return new ApiResult<T>(default, new ApiError(parsed.Error.Message));
            }
            
            // Fallback 
            return new ApiResult<T>(default, new ApiError("Something went wrong processing the request"));
        }
        catch (Exception ex)
        {
            return new ApiResult<T>(default, new ApiError("[Exception] " + ex.Message));
        }
    }
}