using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;

namespace RakuHon;

// TODO: Compare with the server's API endpoints and update outdated calls.
// TODO: Implement new endpoints.

public static class ApiClient
{
    // ASP.NET Core writes camelCase. Web = camelCase + case-insensitive.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static HttpClient? _http;

    public static bool IsAuthenticated { get; set; }

    /// <summary>Call at startup and again after the server URL changes in settings.</summary>
    private static async Task Initialize()
    {
        try
        {
            _http?.Dispose();
            _http = null;

            var url = SettingsService.ServerUrl;
            if (!string.IsNullOrWhiteSpace(url))
            {
                _http = new HttpClient
                {
                    BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                    Timeout = TimeSpan.FromSeconds(10),
                };
            
                _http.DefaultRequestHeaders.UserAgent.Clear();
                _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Raku", "Hon"));
            }

            var token = await SecStorage.GetAuthTokenAsync();
            IsAuthenticated = !string.IsNullOrEmpty(token);
        }
        catch (Exception ex)
        {
            Log.Error("[ApiClient] Initialize failed: " + ex.Message);
        }
    }
    
    // Auth endpoints
    
    /// <summary>Checks if the server allows registration</summary>
    /// <return><c>true</c> if registration is allowed; otherwise, <c>false</c>.</return>
    public static async Task<int> RegistrationAllowedAsync()
    {
        Log.Info("[ApiClient] Checking registration allowed");
        try
        {
            var result = await SendAsync<int>(
                HttpMethod.Get, "auth/check", null, false);

            if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
            {
                Log.Error("[ApiClient] Registration allowed check failed: " + result.Error.Message);
                return -1;
            }
            
            Log.Info($"[ApiClient] Registration said {(result.Value == 0 ? "New User" : "Register")}");
            return result.Value;
        } catch (Exception e)
        {
            Log.Error("[ApiClient] Registration allowed check failed: " + e.Message);
            return -1;
        }
    }

    /// <summary>Registers a new user account and saves the authenticated session when registration succeeds.</summary>
    /// <param name="username">The user name to register.</param>
    /// <param name="password">The password for the new account.</param>
    /// <param name="inviteCode">The optional invite code for the new account.</param>
    /// <return><c>true</c> if registration succeeds and the session is saved; otherwise, <c>false</c>.</return>
    public static async Task<bool> RegisterAsync(string username, string password, string inviteCode = "")
    {
        Log.Info("[ApiClient] Registering new user");
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/register", new RegisterRequest(username, password, inviteCode), auth: false);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error(result.Error.Message);
            return false;
        }

        if (result.Value is null)
        {
            Log.Error("Registration API returned null.");
            return false;
        }

        await SaveSessionAsync(result.Value.Id ,username, password, result.Value.AccessToken);
        return true;
    }

    /// <summary>Authenticates the user with the API and saves the session when login succeeds.</summary>
    /// <param name="username">The user name to authenticate.</param>
    /// <param name="password">The password for the specified user.</param>
    /// <returns>A task that returns the login response result, including the access token on success or an API error on failure.</returns>
    public static async Task<ApiResult<LoginResponse>> LoginAsync(string username, string password)
    {
        Log.Info("[ApiClient] Logging in");
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/login", new LoginRequest(username, password), auth: false);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("Login Error: " + result.Error.Message);
            return result;
        }

        if (result.Value is null)
        {
            Log.Error("Login API returned null.");
            return result;
        }
        
        await SaveSessionAsync(result.Value.Id ,username, password, result.Value.AccessToken);
        return result;
    }

    /// <summary>Deletes the current user account from the server.</summary>
    /// <return><c>true</c> if the account is deleted successfully; otherwise, <c>false</c>.</return>
    public static async Task<bool> DeleteAccountAsync()
    {
        Log.Info("[ApiClient] Deleting account");
        var result = await SendAsync<bool>(
            HttpMethod.Delete, "account/delete", null);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error(result.Error.Message);
            return false;
        }

        return true;
    }
    
    /// <summary>Updates the current user account on the server.</summary>
    /// <return><c>true</c> if the account is updated successfully; otherwise, <c>false</c>.</return>
    public static async Task<bool> UpdatePasswordAsync(string password)
    {
        Log.Info("[ApiClient] Updating password");
        var result = await SendAsync<bool>(
            HttpMethod.Patch, "account/update", password);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error(result.Error.Message);
            return false;
        }

        return true;
    }

    /// <summary>Attempts to sign in using credentials saved in settings and secure storage, then saves the session when authentication succeeds.</summary>
    /// <returns>A task that completes with the login result, including a login response on success or an API error when saved credentials are missing or authentication fails.</returns>
    public static async Task<ApiResult<LoginResponse>> TryAutoLoginAsync()
    {
        Log.Info("[ApiClient] Attempting auto-login");
        var user = SettingsService.UserName;
        var pass = await SecStorage.GetUserPasswordAsync();
        
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            await SecStorage.ClearAuthTokenAsync();
            IsAuthenticated = false;
            Log.Error("No saved credentials.");
            return new ApiResult<LoginResponse>(null, new ApiError("No saved credentials."));
        }

        var result = await LoginAsync(user, pass);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("Login failed: " + result.Error.Message);
            return new ApiResult<LoginResponse>(null, new ApiError(result.Error.Message));
        }
        
        if (result.Value is null)
        {
            Log.Error("Login API returned null.");
            return new ApiResult<LoginResponse>(null, new ApiError("Login API returned null."));
        }
        
        await SaveSessionAsync(result.Value.Id ,user, pass, result.Value.AccessToken);
        return result;
    }

    /// <summary>Saves the authenticated user's session credentials and access token, then marks the API client as authenticated.</summary>
    /// <param name="username">The username to persist for the current session.</param>
    /// <param name="password">The password to store securely for future authentication.</param>
    /// <param name="token">The access token to store securely for authenticated API requests.</param>
    /// <returns>A task that represents the asynchronous save operation.</returns>
    private static async Task SaveSessionAsync(int id, string username, string password, string token)
    {
        SettingsService.UserID = id;
        SettingsService.UserName = username;
        await SecStorage.SetUserPasswordAsync(password);
        await SecStorage.SetAuthTokenAsync(token);
        IsAuthenticated = true;
    }

    // Library endpoints

    /// <summary>Retrieves the authenticated user's manga library from the configured server.</summary>
    /// <return>A task that represents the asynchronous operation. The result contains the manga list when successful, or an empty List when the request fails.</return>
    public static async Task<List<Manga>> GetLibraryAsync()
    {
        var result = await SendAsync<List<Manga>>(HttpMethod.Get, "library", null);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("[API] Failed to retrieve library: " + result.Error.Message);
            return new List<Manga>();
        }
        
        if (result.Value is null)
        {
            Log.Error("[API] Failed to retrieve library: Received null value.");
            return new List<Manga>();
        }
        
        return result.Value;
    }

    /// <summary>Retrieves the authenticated user's library entries, including reading progress and status information.</summary>
    /// <return>A task that resolves to an API result containing the library entries, or an empty List if the request fails.</return>
    public static async Task<List<LibraryEntry>> GetLibraryEntriesAsync()
    {
        var result = await SendAsync<List<LibraryEntry>>(HttpMethod.Get, "library/entries", null);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("[API] Failed to retrieve library entries: " + result.Error.Message);
            return new List<LibraryEntry>();
        }
        
        if (result.Value is null)
        {
            Log.Error("[API] Failed to retrieve library entries: Received null value.");
            return new List<LibraryEntry>();
        }
        
        return result.Value;
    }

    /// <summary>Requests a server-side rescan of the authenticated user's library.</summary>
    /// <return>The API result containing <c>true</c> if the rescan request succeeds; otherwise false.</return>
    public static async Task<bool> RescanLibrary()
    {
        var result = await SendAsync<bool>(HttpMethod.Patch, "library/rescan", null);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("[API] Failed to request library rescan: " + result.Error.Message);
            return false;
        }
        
        return result.Value;
    }
    
    // Manga endpoints

    /// <summary>Updates the reading progress and library status for a manga on the server.</summary>
    /// <param name="entry">The object of the manga to update.</param>
    /// <returns>A task that returns the API result containing the server message response.</returns>
    public static async Task<bool> UpdateProgressAsync(LibraryEntry entry)
    {
        var request = new LibraryEntryRequest(entry.CurrentChapter, entry.CurrentPage, entry.Status, entry.Score);
        
        var result = await SendAsync<MessageResponse>(
            HttpMethod.Patch, $"manga/progress/{entry.MangaId}", request);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("[API] Failed to update progress: " + result.Error.Message);
            return false;
        }
        
        return true;
    }
    
    public static async Task<List<MangaFile>> DownloadChapterList()
    {
        var result = await SendAsync<List<MangaFile>>(
            HttpMethod.Get, $"manga/all", null);
        
        if (result.Value is null || result.Value.Count == 0 || result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Log.Error("[API] Failed to update progress: " + result.Error?.Message);
            return [];
        }
        
        var sortedResult = result.Value.OrderBy(x => x.MangaId).ThenBy(x => x.ChapterNumber).ToList();
        
        return sortedResult;
    }

    /// <summary>Downloads the specified manga chapter from the configured server to the local cache.</summary>
    /// <param name="mangaId">The identifier of the manga containing the chapter.</param>
    /// <param name="chapter">The chapter number to download.</param>
    /// <returns>An API result containing the cached file path, or null if the download fails or no server is configured.</returns>
    public static async Task<string> DownloadChapterAsync(
        int mangaId, int chapter)
    {
        if (_http is null)
        {
            await Initialize();
        }
        
        Retry:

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
                Log.Error("[Internal / DownloadApi] Json Deserialization failed: " + ex.Message);
                return "";
            }
            
            if (result is null)
            {
                Log.Error("[Internal / DownloadApi] Download returned empty response...");
                return "";
            }

            if (!response.IsSuccessStatusCode)
            {
                if (result.Error is null)
                {
                    Log.Error("[Internal] Download API failed: " + response.StatusCode);
                    return "";
                }

                var error = result.Error;

                if (response.StatusCode is HttpStatusCode.Unauthorized)
                {
                    Log.Error("[DownloadChapters] Unautharized, trying to relogin...");
                    var res = await LoginAsync(SettingsService.UserName, await SecStorage.GetUserPasswordAsync());
                    if (res.Error is not null)
                    {
                        Log.Error("[DownloadChapters] Failed to relogin, returning null...");
                        return "";
                    }
                    goto Retry;
                }
                
                if (string.IsNullOrWhiteSpace(error.Message))
                {
                    Log.Error("[DownloadChapters] Download API failed: " + response.StatusCode);
                    return "";
                }
                    
                Log.Error($"[DownloadChapters] Download failed: {error.Message}");
                return "";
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
            
            return downloadPath;
        }
        catch (Exception ex)
        {
            Log.Error($"Download failed ({ex.Message})");
            return "";
        }
    }

    // Internals

    /// <summary>Applies the saved bearer authentication token to the specified HTTP request when one is available.</summary>
    /// <param name="request">The HTTP request message to update with the authorization header.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task ApplyAuthAsync(HttpRequestMessage request)
    {
        var token = await SecStorage.GetAuthTokenAsync();
        if (string.IsNullOrEmpty(token))
        {
            Log.Error("[API] No auth token in secure storage — sending anonymous request.");
            return;
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }
    
    /// <summary>
    /// Fires a request to the API to automatically reauthenticate the user.
    /// </summary>
    /// <returns>A bool if the reauthentication was successful.</returns>
    private static async Task<bool> ReauthenticateAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecStorage.GetUserPasswordAsync();

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            return false;

        var res = await LoginAsync(user, pass);
        return res.Error is null
               && res.Value is not null
               && !string.IsNullOrEmpty(res.Value.AccessToken);
    }

    /// <summary>Sends a request to the API and returns the response as a result wrapper.</summary>
    /// <typeparam name="T">The expected type of the response value.</typeparam>
    /// <param name="method">The HTTP method to use.</param>
    /// <param name="endpoint">The relative API endpoint path.</param>
    /// <param name="body">The request body to serialize, or null when no body is required.</param>
    /// <param name="auth">Whether authentication should be included with the request.</param>
    /// <returns>An API result containing the response value, or an error if the request fails.</returns>
    private static async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string endpoint, object? body,
        bool auth = true)
    {
        if (_http is null)
            await Initialize();

        if (_http is null)
            return new ApiResult<T>(default, new ApiError("[Internal] HTTP client is null."));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(method, endpoint);

                if (body is not null)
                    request.Content = JsonContent.Create(body, options: Json);

                if (auth)
                    await ApplyAuthAsync(request);

                using var response = await _http.SendAsync(request);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    Log.Error($"[API] 401 on {endpoint}. WWW-Authenticate: {response.Headers.WwwAuthenticate}");

                    // auth == false means this IS the login/register call — never recurse into it.
                    if (auth && attempt == 0 && await ReauthenticateAsync())
                    {
                        Log.Info($"[API] Re-authenticated, retrying {endpoint}.");
                        continue;
                    }

                    Globals.RaiseError("Login to API failed, please re-login.");
                    return new ApiResult<T>(default, new ApiError("Unauthorized."));
                }

                var raw = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                    return new ApiResult<T>(default,
                        new ApiError($"{(int)response.StatusCode} {response.StatusCode}: {raw}"));

                ApiResult<T>? result;
                try
                {
                    result = JsonSerializer.Deserialize<ApiResult<T>>(raw, Json);
                }
                catch (Exception ex)
                {
                    return new ApiResult<T>(default, new ApiError("Json Deserialization failed: " + ex.Message));
                }

                return result ?? new ApiResult<T>(default, new ApiError("Json Deserialization failed."));
            }
            catch (Exception ex)
            {
                return new ApiResult<T>(default, new ApiError("[Exception] " + ex.Message));
            }
        }

        return new ApiResult<T>(default, new ApiError("Unauthorized."));
    }
    
    public static async Task<string> TestApi(string url)
    {
        HttpClient http;
        
        Log.Info("Testing API at: " + url);

        if (Connectivity.NetworkAccess is not NetworkAccess.Internet)
        {
            Log.Error("No internet connection");
            return string.Empty;
        }
            
        if (!string.IsNullOrWhiteSpace(url))
        {
            Log.Info("Creating HTTP client");
            http = new HttpClient
            {
                BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(3)
            };
        }
        else
        {
            Log.Error("Invalid URL");
            return string.Empty;
        }
            
        var result = await http.GetAsync("health");
        
        Log.Info($"[TestApi] Server response: {result.StatusCode.ToString()}");
            
        if (!result.IsSuccessStatusCode)
        {
            Log.Error($"[TestApi] Server Error: {result.StatusCode}");
            return string.Empty;
        }
            
        return "OK";
    }
    
}