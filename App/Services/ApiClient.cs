using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace RakuHon;

public class ApiClient
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private string? _authToken;
    
    public ApiClient(string baseUrl)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(_baseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }
    
    public void SetAuthToken(string? token)
    {
        _authToken = token;
        
        if (token != null)
        {
            _httpClient.DefaultRequestHeaders.Authorization = 
                new AuthenticationHeaderValue("Bearer", token);
        }
        else
        {
            _httpClient.DefaultRequestHeaders.Authorization = null;
        }
    }
    
    public async Task<AuthResponse?> RegisterAsync(string username, string password)
    {
        var request = new { username, password };
        var response = await PostAsync<AuthResponse>("/api/auth/register", request);
        
        if (response != null)
        {
            SetAuthToken(response.Token);
        }
        
        return response;
    }
    
    public async Task<AuthResponse?> LoginAsync(string username, string password)
    {
        var request = new { username, password };
        var response = await PostAsync<AuthResponse>("/api/auth/login", request);
        
        if (response != null)
        {
            SetAuthToken(response.Token);
        }
        
        return response;
    }
    
    public async Task<List<LibraryEntryDto>?> GetLibraryAsync()
    {
        return await GetAsync<List<LibraryEntryDto>>("/api/library");
    }
    
    public async Task<bool> AddToLibraryAsync(int mangaId, AniObject.MediaEntryStatus status)
    {
        var request = new
        {
            mangaId,
            currentChapter = 0,
            currentPage = 0,
            score = (int?)null,
            status
        };
        
        var response = await PostAsync<object>("/api/library", request);
        return response != null;
    }
    
    public async Task<bool> UpdateProgressAsync(int mangaId, int chapter, int page)
    {
        var request = new { chapter, page };
        var response = await PatchAsync<object>($"/api/library/{mangaId}/progress", request);
        return response != null;
    }
    
    public async Task<List<MangaDto>?> GetAllMangaAsync()
    {
        return await GetAsync<List<MangaDto>>("/api/manga");
    }
    
    public async Task<MangaDto?> GetMangaAsync(int id)
    {
        return await GetAsync<MangaDto>($"/api/manga/{id}");
    }
    
    public async Task<List<ChapterDto>?> GetChaptersAsync(int mangaId)
    {
        return await GetAsync<List<ChapterDto>>($"/api/manga/{mangaId}/chapters");
    }
    
    public async Task<string?> DownloadChapterAsync(int mangaId, int chapter, IProgress<double>? progress = null)
    {
        var url = $"{_baseUrl}/api/manga/{mangaId}/chapters/{chapter}";
        
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        
        if (!response.IsSuccessStatusCode)
        {
            return null;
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
            
            if (totalBytes > 0 && progress != null)
            {
                progress.Report((double)totalRead / totalBytes);
            }
        }
        
        return localPath;
    }
    
    private async Task<T?> GetAsync<T>(string endpoint)
    {
        try
        {
            var response = await _httpClient.GetAsync(endpoint);
            
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                SetAuthToken(null);
                return default;
            }
            
            response.EnsureSuccessStatusCode();
            
            return await response.Content.ReadFromJsonAsync<T>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GET {endpoint} failed: {ex.Message}");
            return default;
        }
    }
    
    private async Task<T?> PostAsync<T>(string endpoint, object data)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(endpoint, data);
            
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                SetAuthToken(null);
                return default;
            }
            
            response.EnsureSuccessStatusCode();
            
            return await response.Content.ReadFromJsonAsync<T>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"POST {endpoint} failed: {ex.Message}");
            return default;
        }
    }
    
    private async Task<T?> PatchAsync<T>(string endpoint, object data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await _httpClient.PatchAsync(endpoint, content);
            
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                SetAuthToken(null);
                return default;
            }
            
            response.EnsureSuccessStatusCode();
            
            return await response.Content.ReadFromJsonAsync<T>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"PATCH {endpoint} failed: {ex.Message}");
            return default;
        }
    }
    
}