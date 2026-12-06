using System.Collections.Concurrent;
using System.Text;
using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using Kavita.AniListNet;
using RakuHon;
using RakuHon.Server;

Console.WriteLine("- - - - - Starting Server - - - - -");

var builder = WebApplication.CreateBuilder(args);
Env.Load();

var success = FileServer.Initialize();

if (!success)
{
    Console.WriteLine("Failed to initialize FileServer. Shutting down...");
    return;
}

string? debugVar = Environment.GetEnvironmentVariable("DEBUG_LOGS")?.ToLower();

if (debugVar is "true")
{
    Globals.IsDebug = true;
}

if (string.IsNullOrWhiteSpace(Globals.MangaPath))
{
    Console.WriteLine("Manga path is missing. Shutting down...");
    return;
}

// --- JWT Secret Management ---
string secretFilePath = Path.Combine(AppContext.BaseDirectory, "jwt.secret");
if (File.Exists(secretFilePath))
{
    Globals.JwtSecret = File.ReadAllText(secretFilePath).Trim();
}
else
{
    const string allowedChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    Globals.JwtSecret = System.Security.Cryptography.RandomNumberGenerator.GetString(allowedChars, 64);
    File.WriteAllText(secretFilePath, Globals.JwtSecret);
    if (Globals.IsDebug)
        Console.WriteLine("Generated and saved new JWT secret to jwt.secret");
}

string jwtIssuer = "RakuHon.Server";
string jwtAudience = "RakuHon.App";

// Configure JWT Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Globals.JwtSecret)),
            ValidateIssuerSigningKey = true
        };
    });
builder.Services.AddAuthorization();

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

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

DB.Initialize();
AniListService.Start();

app.UseCors("AllowFrontend");

// --- Rate Limiting Middleware ---
var rateLimitStore = new ConcurrentDictionary<string, RateLimitInfo>();

app.Use(async (context, next) =>
{
    bool hasRakuHonHeader = context.Request.Headers.ContainsKey("RakuHon");
    
    if (!hasRakuHonHeader)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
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

app.UseAuthentication();
app.UseAuthorization();
app.MapEndpoints();

if (Globals.IsDebug)
    Console.WriteLine("Starting initial manga directory scan...");

await StorageScanner.FullScan();

if (Globals.IsDebug)
    Console.WriteLine("Initial scan complete.");

FileWatcher.Start();

app.Run();

Console.WriteLine("- - - - - Server fully started - - - - -");

var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStopping.Register(() =>
{
    Console.WriteLine("Stopping server...");
    FileWatcher.Stop();
    AniListService.Stop();
});


public class RateLimitInfo
{
    [System.Text.Json.Serialization.JsonConstructor]
    public RateLimitInfo() { }
    public List<DateTime> Requests { get; set; } = new();
    public DateTime BlockedUntil { get; set; } = DateTime.MinValue;
}