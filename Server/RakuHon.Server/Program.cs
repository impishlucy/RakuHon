using System.Collections.Concurrent;
using System.Diagnostics;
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

string? debugVar = Environment.GetEnvironmentVariable("DEBUG")?.ToLower();

if (debugVar is "enabled")
{
    Globals.IsDebug = true;
}

string? portVar = Environment.GetEnvironmentVariable("PORT");
if (portVar is null || string.IsNullOrWhiteSpace(portVar))
{
    portVar = "5000";
}

string? ipVar = Environment.GetEnvironmentVariable("IP");
if (ipVar is null || string.IsNullOrWhiteSpace(ipVar))
{
    ipVar = "127.0.0.1";
}

builder.WebHost.UseUrls($"http://{ipVar}:{portVar}");

Console.WriteLine($"Starting Server on http://{ipVar}:{portVar}...");


var success = FileServer.Initialize();

if (!success)
{
    Console.WriteLine("Failed to initialize FileServer. Shutting down...");
    return;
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
Stop.Lifetime = app.Lifetime;

DB.Initialize();
AniListService.Start();

app.UseCors("AllowFrontend");

// --- Rate Limiting Middleware ---
var rateLimitStore = new ConcurrentDictionary<string, RateLimitInfo>();
var sweepGate = new object();
var lastSweep = Stopwatch.GetTimestamp();

app.Use(async (context, next) =>
{
    bool hasRakuHonHeader = context.Request.Headers.UserAgent.Any(u => u != null && u.Contains("Raku/Hon"));
    
    if (!hasRakuHonHeader)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    
    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var now = DateTime.UtcNow;
    
    // Atomic create-or-get: no lost buckets on concurrent first-hit.
    var rateInfo = rateLimitStore.GetOrAdd(clientIp, _ => new RateLimitInfo());

    bool blocked;
    int retryAfter;

    // Entire prune -> check -> record is one atomic unit per IP.
    lock (rateInfo.Gate)
    {
        rateInfo.LastSeen = now;

        if (rateInfo.BlockedUntil > now)
        {
            blocked = true;
            retryAfter = (int)Math.Ceiling((rateInfo.BlockedUntil - now).TotalSeconds);
        }
        else
        {
            rateInfo.Requests.RemoveAll(r => r < now.AddSeconds(-5));

            if (rateInfo.Requests.Count >= 30)
            {
                rateInfo.BlockedUntil = now.AddMinutes(1);
                blocked = true;
                retryAfter = 120;
            }
            else
            {
                rateInfo.Requests.Add(now);
                blocked = false;
                retryAfter = 0;
            }
        }
    }

    if (blocked)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.Response.WriteAsJsonAsync(new ErrorRetryResponse(
            "Rate limit exceeded. Try again later.", retryAfter));
        return;
    }

    // Opportunistic eviction so the store can't grow forever.
    if (Stopwatch.GetElapsedTime(lastSweep).TotalMinutes >= 5 &&
        Monitor.TryEnter(sweepGate))
    {
        try
        {
            lastSweep = Stopwatch.GetTimestamp();
            var cutoff = now.AddMinutes(-10);
            foreach (var kv in rateLimitStore)
            {
                if (kv.Value.LastSeen < cutoff && kv.Value.BlockedUntil < now)
                    rateLimitStore.TryRemove(kv.Key, out _);
            }
        }
        finally { Monitor.Exit(sweepGate); }
    }

    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.MapEndpoints();

Console.WriteLine("Starting initial manga directory scan...");
await StorageScanner.FullScan();
Console.WriteLine("Initial manga scan complete.");

FileWatcher.Start();
Console.WriteLine("Started File watcher");

Console.WriteLine("- - - - - Server fully started - - - - -");
app.Run();

var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStopping.Register(() =>
{
    Console.WriteLine("Stopping server...");
    FileWatcher.Stop();
    AniListService.Stop();
});


public class RateLimitInfo
{
    public readonly object Gate = new();
    public readonly List<DateTime> Requests = new();
    public DateTime BlockedUntil;
    public DateTime LastSeen;
}
