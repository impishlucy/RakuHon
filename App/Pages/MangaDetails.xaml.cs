using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace RakuHon;

public partial class MangaDetails
{
    private Manga manga;
    private float chapter;
    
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
            var db = await Database.GetConnectionAsync();
            var status = await db.Table<LibraryEntry>().Where(x => x.MangaId == manga.Id).FirstOrDefaultAsync();
            await db.CloseAsync();
            // Top Banner
            var image = await ImageLoader.CreateView(await Storage.TryGetMangaBanner(manga.Id, manga.BannerImageUrl));
            BannerHolder.WidthRequest = image.WidthRequest;
            BannerHolder.HeightRequest = image.HeightRequest;
            BannerHolder.Children.Add(image);

            // Info Stuff
            MangaTitle.Text = manga.Title;
            MangaTitle.LineBreakMode = LineBreakMode.TailTruncation;
            MangaTitle.MaxLines = 1;
            
            Description.Text = manga.Description;
            Author.Text = manga.Author;
            Status.Text = manga.Status.ToString();
            Adult.Text = manga.IsAdult ? "Adult only" : "All ages";
            Chapters.Text = manga.TotalChapters.ToString(CultureInfo.InvariantCulture);
            if (status != null)
            {
                Log.Info($"Current status: {status.Status}");
                ReadingStatus.Text = status.Status.ToString();
                ChaptersRead.Text = status.CurrentChapter.ToString(CultureInfo.InvariantCulture);
                
                if (status.CurrentChapter > 0)
                {
                    Log.Info($"Current chapter: {status.CurrentChapter}");
                    ContinueButton.IsVisible = true;
                    ContinueButton.IsEnabled = true;
                    chapter = status.CurrentChapter;
                }
            }
            else
            {
                Log.Info("No status found");
                ReadingStatus.Text = "Unread";
                ChaptersRead.Text = "0";
            }

            var parent = ChapterStack;
            var files = await Storage.GetAvailableFiles(manga.Id);
            
            foreach (var file in files)
            {
                var button = new Button();
                button.Text = "Chapter " + file.ChapterNumber;
                button.Clicked += OnChapterClicked;
                parent.Children.Add(button);
            }
        }
        catch (Exception ex)
        {
            Log.Error("[MangaDetails] Boot failed: " + ex.Message);
        }
    }
    
    void OnChapterClicked(object? sender, EventArgs e)
    {
        try
        {
            if (sender == null)
                return;

            chapter = GetChapterfromButtonName(((Button)sender).Text);

            Globals.PushPage(new MangaReader(manga.Id, chapter));

        } catch (Exception ex)
        {
            Log.Error("[MangaDetails] OnChapterClicked failed: " + ex.Message);
        }
    }

    int GetChapterfromButtonName(string name)
    {
        return int.Parse(name.Remove(8));   
    }

    private void ContinueReadingButtonOnClicked(object? sender, EventArgs e)
    {
        Globals.PushPage(new MangaReader(manga.Id, chapter));
    }

    private void DescriptionOnClicked(object? sender, EventArgs e)
    {
        if (Description.LineBreakMode == LineBreakMode.TailTruncation)
            Description.LineBreakMode = LineBreakMode.WordWrap;
        else
            Description.LineBreakMode = LineBreakMode.TailTruncation;
    }
}