using System;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace RakuHon;

public partial class MangaDetails
{
    private Manga manga;
    public MangaDetails(Manga passedManga)
    {
        InitializeComponent();
        manga = passedManga;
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
            Log.Error("[MangaDetails] Boot failed: " + ex.Message);
        }
    }
    
    async Task Boot()
    {
        try
        {
            var image = await ImageLoader.CreateView(await Storage.TryGetMangaBanner(manga.Id, manga.BannerImageUrl));
            BannerHolder.WidthRequest = image.WidthRequest;
            BannerHolder.HeightRequest = image.HeightRequest;
            BannerHolder.Children.Add(image);

            MangaTitle.Text = manga.Title;
            MangaTitle.LineBreakMode = LineBreakMode.TailTruncation;
            MangaTitle.MaxLines = 2;
            
            
        }
        catch (Exception ex)
        {
            Log.Error("[MangaDetails] Boot failed: " + ex.Message);
        }
    }
}