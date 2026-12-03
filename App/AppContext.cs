namespace RakuHon;

public class AppContext
{
    public static bool AllowSwipeBack { get; set; } = true;
    
    public static bool IsOffline { get; set; } = false;
    
    public static bool IsLight => Application.Current?.RequestedTheme != AppTheme.Dark;
    public static bool IsDark => !IsLight;
}