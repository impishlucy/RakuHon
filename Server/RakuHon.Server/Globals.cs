global using AniObject = Kavita.AniListNet.Objects;
global using AniList = Kavita.AniListNet.Objects;

/// <summary>
/// Provides global application configuration state shared across the server process.
/// </summary>
public static class Globals
{
    public static string JwtSecret = "";
    public static string MangaPath = "";
    public static bool IsDebug = false;
    public const string JwtIssuer   = "RakuHon.Server";
    public const string JwtAudience = "RakuHon";
}