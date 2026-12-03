namespace RakuHon;

public static class SettingsService
{
    private const string ThemeKey = "theme";
    private const string AutoDownloadKey = "auto_download";
    private const string CacheSizeKey = "cache_size_gb";
    
    public static async Task<AppTheme> GetThemeAsync()
    {
        var db = await Database.GetConnectionAsync();
        var setting = await db.FindAsync<Setting>(ThemeKey);
        return setting != null ? Enum.Parse<AppTheme>(setting.Value) : AppTheme.Light;
    }
    
    public static async Task SetThemeAsync(AppTheme theme)
    {
        var db = await Database.GetConnectionAsync();
        var setting = new Setting { Key = ThemeKey, Value = theme.ToString() };
        
        var existing = await db.FindAsync<Setting>(ThemeKey);
        if (existing != null)
        {
            await db.UpdateAsync(setting);
        }
        else
        {
            await db.InsertAsync(setting);
        }
        
        Application.Current!.UserAppTheme = theme;
    }
    
    public static async Task<bool> GetAutoDownloadAsync()
    {
        var db = await Database.GetConnectionAsync();
        var setting = await db.FindAsync<Setting>(AutoDownloadKey);
        return setting != null && bool.Parse(setting.Value);
    }
    
    public static async Task SetAutoDownloadAsync(bool enabled)
    {
        var db = await Database.GetConnectionAsync();
        var setting = new Setting { Key = AutoDownloadKey, Value = enabled.ToString() };
        
        var existing = await db.FindAsync<Setting>(AutoDownloadKey);
        if (existing != null)
        {
            await db.UpdateAsync(setting);
        }
        else
        {
            await db.InsertAsync(setting);
        }
    }
    
    public static async Task<int> GetCacheSizeGbAsync()
    {
        var db = await Database.GetConnectionAsync();
        var setting = await db.FindAsync<Setting>(CacheSizeKey);
        return setting != null ? int.Parse(setting.Value) : 2;
    }
    
    public static async Task SetCacheSizeGbAsync(int sizeGb)
    {
        var db = await Database.GetConnectionAsync();
        var setting = new Setting { Key = CacheSizeKey, Value = sizeGb.ToString() };
        
        var existing = await db.FindAsync<Setting>(CacheSizeKey);
        if (existing != null)
        {
            await db.UpdateAsync(setting);
        }
        else
        {
            await db.InsertAsync(setting);
        }
    }
}