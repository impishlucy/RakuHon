using RakuHon;
using System.Collections.Concurrent;
using DotNetEnv;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
Env.Load();

FileServer.mangaPath = Environment.GetEnvironmentVariable("MANGA_PATH") ?? String.Empty;

if (FileServer.mangaPath == String.Empty)
{
    Console.WriteLine("Manga path is missing. Shutting down...");
    return;
}

builder.Services.AddSingleton<Database>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// var db = app.Services.GetRequiredService<Database>();
// if (!db.CheckDBHealth())
// {
//     Console.WriteLine("Database health check failed. Shutting down...");
//     return;
// }

app.UseCors("AllowFrontend");

var rateLimitStore = new ConcurrentDictionary<string, RateLimitInfo>();

app.Use(async (context, next) =>
{
    var userAgent = context.Request.Headers["User-Agent"].ToString();
    bool isUnityAgent = userAgent.Contains("Unity", StringComparison.OrdinalIgnoreCase);
    bool hasRakuHonHeader = context.Request.Headers.ContainsKey("RakuHon");
    
    // If it's NOT Unity AND the RakuHon header is missing, block it
    if (!isUnityAgent && !hasRakuHonHeader)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound; // Bad Request
        return;
    }
    
    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var now = DateTime.UtcNow;
    
    if (!rateLimitStore.TryGetValue(clientIp, out var rateInfo))
    {
        rateInfo = new RateLimitInfo();
        rateLimitStore[clientIp] = rateInfo;
    }
    
    if (rateInfo.BlockedUntil > now)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.Response.WriteAsJsonAsync(new ErrorRetryResponse(
            "Too many requests. Try again later.",
            (int)(rateInfo.BlockedUntil - now).TotalSeconds 
        ));
        return;
    }
    
    rateInfo.Requests.RemoveAll(r => r < now.AddSeconds(-5));
    
    if (rateInfo.Requests.Count >= 15)
    {
        rateInfo.BlockedUntil = now.AddMinutes(2);
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.Response.WriteAsJsonAsync(new ErrorRetryResponse(
            "Rate limit exceeded. Blocked for 2 minutes.",
            120 
        ));
        return;
    }
    
    rateInfo.Requests.Add(now);
    
    await next();
});

string secretFilePath = Path.Combine(AppContext.BaseDirectory, "jwt.secret");
string jwtKey;

if (File.Exists(secretFilePath))
{
    jwtKey = File.ReadAllText(secretFilePath).Trim();
}
else
{
    const string allowedChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    jwtKey = System.Security.Cryptography.RandomNumberGenerator.GetString(allowedChars, 64);

    File.WriteAllText(secretFilePath, jwtKey);
    Console.WriteLine("Generated and saved new JWT secret to jwt.secret");
}

string jwtIssuer = "RakuHon.Server";
string jwtAudience = "RakuHon.App";

app.MapEndpoints(jwtKey, jwtIssuer, jwtAudience);

app.Run();

public class RateLimitInfo
{
    [System.Text.Json.Serialization.JsonConstructor]
    public RateLimitInfo() { }
    public List<DateTime> Requests { get; set; } = new();
    public DateTime BlockedUntil { get; set; } = DateTime.MinValue;
}

public record UrlResponse(string url);
public record ErrorResponse(string error);
public record ErrorRetryResponse(string error, int retryAfter);
public record MessageResponse(string message);
public record LoginResponse(string accessToken, string refreshToken, int expiresIn);