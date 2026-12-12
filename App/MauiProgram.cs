using System;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using SkiaSharp.Views.Maui.Controls.Hosting;
using Lucide.Maui;

namespace RakuHon;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Apple platforms link the system sqlite3; Android uses e_sqlite3.
#if IOS
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
#else
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
#endif
        
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseSkiaSharp()
            .UseLucideIcons()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        try
        {
            SQLitePCL.raw.sqlite3_libversion();
            Log.Info("[SQLite] provider OK");
        }
        catch (Exception ex)
        {
            Log.Error($"[SQLite] NOT initialized: {ex.Message}");
        }
#endif
        return builder.Build();
    }
}