namespace RakuHon;

public class AppContext
{
    public static bool IsLoggedIn { get; set; } = false;
    public static string UserName { get; set; } = "";
    public static bool IsAdmin { get; set; } = false;
    public static bool ManualDarkMode { get; set; } = false;
    public static string ServerUrl { get; set; } = "";
    public static string AccessToken { get; set; } = "";
    public static string RefreshToken { get; set; } = "";
    public static string AnilistToken { get; set; } = "";
    public static bool AllowSwipeBack { get; set; } = true;
    
    public static bool IsLight => Application.Current?.RequestedTheme != AppTheme.Dark;
    public static bool IsDark => !IsLight;
}