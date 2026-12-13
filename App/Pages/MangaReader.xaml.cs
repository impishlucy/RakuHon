using System;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace RakuHon;

public partial class MangaReader
{
    public MangaReader(int manga, float chapter)
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }
    
    async void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        if (SettingsService.Theme == AppTheme.Light)
        {
            CreateBackButton();
        }

        try
        {
            await Boot();
        }
        catch (Exception ex)
        {
            Log.Error("[ModernReader] Boot failed: " + ex.Message);
        }
    }
    
    async Task Boot()
    {
        try
        {
            
        }catch (Exception ex)
        {

        }
    }
}