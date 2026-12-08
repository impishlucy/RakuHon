using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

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
    private static void Initialize()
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
            string buildMode;
            
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Raku", "Hon"));
        }

        var token = SecStorage.GetAuthTokenAsync().Result;
        IsAuthenticated = !string.IsNullOrEmpty(token);
    }
    
    // Auth endpoints
    
    /// <summary>Checks if the server allows registration</summary>
    /// <return><c>true</c> if registration is allowed; otherwise, <c>false</c>.</return>
    public static async Task<int> RegistrationAllowedAsync()
    {
        var result = await SendAsync<int>(
            HttpMethod.Get, "auth/check", null, false);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            return -1;
        }

        return result.Value;
    }

    /// <summary>Registers a new user account and saves the authenticated session when registration succeeds.</summary>
    /// <param name="username">The user name to register.</param>
    /// <param name="password">The password for the new account.</param>
    /// <param name="inviteCode">The optional invite code for the new account.</param>
    /// <return><c>true</c> if registration succeeds and the session is saved; otherwise, <c>false</c>.</return>
    public static async Task<bool> RegisterAsync(string username, string password, string inviteCode = "")
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/register", new RegisterRequest(username, password, inviteCode), auth: false);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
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

    /// <summary>Authenticates the user with the API and saves the session when login succeeds.</summary>
    /// <param name="username">The user name to authenticate.</param>
    /// <param name="password">The password for the specified user.</param>
    /// <returns>A task that returns the login response result, including the access token on success or an API error on failure.</returns>
    public static async Task<ApiResult<LoginResponse>> LoginAsync(string username, string password)
    {
        var result = await SendAsync<LoginResponse>(
            HttpMethod.Post, "auth/login", new LoginRequest(username, password), auth: false);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Globals.RaiseError(result.Error.Message);
            return result;
        }

        if (result.Value is null)
        {
            Globals.RaiseError("Login API returned null.");
            return result;
        }
        
        await SaveSessionAsync(username, password, result.Value.AccessToken);
        return result;
    }

    /// <summary>Deletes the current user account from the server.</summary>
    /// <return><c>true</c> if the account is deleted successfully; otherwise, <c>false</c>.</return>
    public static async Task<bool> DeleteAccountAsync()
    {
        var result = await SendAsync<bool>(
            HttpMethod.Delete, "account/delete", null);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Globals.RaiseError(result.Error.Message);
            return false;
        }

        return true;
    }
    
    /// <summary>Updates the current user account on the server.</summary>
    /// <return><c>true</c> if the account is updated successfully; otherwise, <c>false</c>.</return>
    public static async Task<bool> UpdatePasswordAsync(string password)
    {
        var result = await SendAsync<bool>(
            HttpMethod.Patch, "account/update", password);

        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Globals.RaiseError(result.Error.Message);
            return false;
        }

        return true;
    }

    /// <summary>Attempts to sign in using credentials saved in settings and secure storage, then saves the session when authentication succeeds.</summary>
    /// <returns>A task that completes with the login result, including a login response on success or an API error when saved credentials are missing or authentication fails.</returns>
    public static async Task<ApiResult<LoginResponse>> TryAutoLoginAsync()
    {
        var user = SettingsService.UserName;
        var pass = await SecStorage.GetUserPasswordAsync();
        
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            await SecStorage.ClearAuthTokenAsync();
            IsAuthenticated = false;
            Globals.RaiseError("No saved credentials.");
            return new ApiResult<LoginResponse>(null, new ApiError("No saved credentials."));
        }

        var result = await LoginAsync(user, pass);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
        {
            Globals.RaiseError(result.Error.Message);
            return new ApiResult<LoginResponse>(null, new ApiError(result.Error.Message));
        }
        
        if (result.Value is null)
        {
            Globals.RaiseError("Login API returned null.");
            return new ApiResult<LoginResponse>(null, new ApiError("Login API returned null."));
        }
        
        await SaveSessionAsync(user, pass, result.Value.AccessToken);
        return result;
    }

    /// <summary>Saves the authenticated user's session credentials and access token, then marks the API client as authenticated.</summary>
    /// <param name="username">The username to persist for the current session.</param>
    /// <param name="password">The password to store securely for future authentication.</param>
    /// <param name="token">The access token to store securely for authenticated API requests.</param>
    /// <returns>A task that represents the asynchronous save operation.</returns>
    private static async Task SaveSessionAsync(string username, string password, string token)
    {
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
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message)) return new List<Manga>();
        
        if (result.Value is null) return new List<Manga>();
        
        return result.Value;
    }

    /// <summary>Retrieves the authenticated user's library entries, including reading progress and status information.</summary>
    /// <return>A task that resolves to an API result containing the library entries, or an empty List if the request fails.</return>
    public static async Task<List<LibraryEntry>> GetLibraryEntriesAsync()
    {
        var result = await SendAsync<List<LibraryEntry>>(HttpMethod.Get, "library/entries", null);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message)) return new List<LibraryEntry>();
        
        if (result.Value is null) return new List<LibraryEntry>();
        
        return result.Value;
    }

    /// <summary>Requests a server-side rescan of the authenticated user's library.</summary>
    /// <return>The API result containing <c>true</c> if the rescan request succeeds; otherwise false.</return>
    public static async Task<bool> RescanLibrary()
    {
        var result = await SendAsync<bool>(HttpMethod.Patch, "library/rescan", null);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message)) return false;
        
        return result.Value;
    }
    
    // Manga endpoints

    /// <summary>Updates the reading progress and library status for a manga on the server.</summary>
    /// <param name="mangaId">The identifier of the manga to update.</param>
    /// <param name="currentChapter">The current chapter number to save.</param>
    /// <param name="currentPage">The current page number to save.</param>
    /// <param name="status">The media entry status to apply to the library entry.</param>
    /// <param name="score">The optional score to save for the manga.</param>
    /// <returns>A task that returns the API result containing the server message response.</returns>
    public static async Task<bool> UpdateProgressAsync(
        int mangaId,
        int currentChapter,
        int currentPage,
        AniObject.MediaEntryStatus status,
        int? score = null)
    {
        var request = new LibraryEntryRequest(currentChapter, currentPage, status, score);
        
        var result = await SendAsync<MessageResponse>(
            HttpMethod.Patch, $"manga/progress/{mangaId}", request);
        
        if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message)) return false;
        
        return true;
    }

    /// <summary>Downloads the specified manga chapter from the configured server to the local cache.</summary>
    /// <param name="mangaId">The identifier of the manga containing the chapter.</param>
    /// <param name="chapter">The chapter number to download.</param>
    /// <returns>An API result containing the cached file path, or null if the download fails or no server is configured.</returns>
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

    /// <summary>Applies the saved bearer authentication token to the specified HTTP request when one is available.</summary>
    /// <param name="request">The HTTP request message to update with the authorization header.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private static async Task ApplyAuthAsync(HttpRequestMessage request)
    {
        var token = await SecStorage.GetAuthTokenAsync();
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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
            ApiResult<T>? result;
            try
            {
                result = JsonSerializer.Deserialize<ApiResult<T>>(raw, Json);
            }
            catch (Exception ex)
            {
                return new ApiResult<T>(default, new ApiError("[Internal] Json Deserialization failed: " + ex.Message));
            }
            
            if (result is null)
            {
                return new ApiResult<T>(default, new ApiError("[Internal] Json Deserialization failed (response null)"));
            }

            if (response.IsSuccessStatusCode)
            {
                // Edgecase handling
                if (result.Error != null && !string.IsNullOrEmpty(result.Error.Message))
                    Globals.RaiseError("[WARN] Api Status OK, but error present: " + result.Error.Message);
                
                // Everything is as expected, return the result result.
                return result;
            }
            
            if (!response.IsSuccessStatusCode)
            {
                // Edgecase handling
                // API error, but also no error message in the response.
                if (result.Error == null || string.IsNullOrEmpty(result.Error.Message))
                {
                    if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    {
                        if (auth)
                        {
                            await SecStorage.ClearAuthTokenAsync();
                            IsAuthenticated = false;
                        }
                        return new ApiResult<T>(default, new ApiError("Invalid credentials or session expired."));
                    }
                
                    return new ApiResult<T>(default, new ApiError(response.StatusCode.ToString()));
                }
                
                // Display the error message.
                return new ApiResult<T>(default, new ApiError(result.Error.Message));
            }
            
            // Fallback 
            return new ApiResult<T>(default, new ApiError("Something went wrong processing the request"));
        }
        catch (Exception ex)
        {
            return new ApiResult<T>(default, new ApiError("[Exception] " + ex.Message));
        }
    }
    
    public static async Task<string> TestApi(string url)
    {
        HttpClient http;
            
        if (!string.IsNullOrWhiteSpace(url))
        {
            http = new HttpClient
            {
                BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(3)
            };
        }
        else
        {
            return "Server URL cannot be empty.";
        }
            
        var result = await http.GetAsync("health");
            
        if (!result.IsSuccessStatusCode)
        {
            return "Server is not responding. Is the server running / reachable and the URL correct?";
        }
            
        return "OK";
    }
    
}