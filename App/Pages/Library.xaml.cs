namespace RakuHon;

public partial class Library
{
    private List<Manga>? mangaList;
    private List<LibraryEntry>? mangaDetailsList;
    private const double ItemHeightPercent = 0.25;  // 25% of screen height
    private bool manualRefresh = false;
    
    public Library()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }
    
    void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        if (SettingsService.Theme == AppTheme.Light)
        {
            CreateBackButton();
        }
        
        // Calculate Grid row height
        var itemHeight = Height * ItemHeightPercent;
        var rowDefinition = new RowDefinition { Height = new GridLength(itemHeight) };
        MangaGrid.RowDefinitions.Clear();
        MangaGrid.RowDefinitions.Add(rowDefinition);
        
        Task.Run(Boot);
    }

    async Task Boot()
    {
        try
        {
            var db = await Database.GetConnectionAsync();
            
            if (Connectivity.NetworkAccess is NetworkAccess.Internet)
            {
                // Try to update the local database (if outdated)

                if (DateTime.UtcNow - SettingsService.MangaDatabaseLastUpdated 
                    > TimeSpan.FromMinutes(SettingsService.MangaDatabaseUpdateInterval) || manualRefresh)
                {
                    var downloadedMangaList = await ApiClient.GetLibraryAsync();
                    if (downloadedMangaList.Count > 0)
                    {
                        mangaList = downloadedMangaList;
                        await db.DeleteAllAsync<Manga>();
                        await db.InsertAllAsync(mangaList);
                    }
                    else
                    {
                        // Revert to the cached data.
                        mangaList = await db.Table<Manga>().ToListAsync();
                    }
                    
                    var downloadedMangaDetailsList = await ApiClient.GetLibraryEntriesAsync();
                    if (downloadedMangaDetailsList.Count > 0)
                    {
                        mangaDetailsList = downloadedMangaDetailsList;
                        await db.DeleteAllAsync<LibraryEntry>();
                        await db.InsertAllAsync(mangaDetailsList);
                    }
                    else
                    {
                        // Revert to the cached data.
                        mangaDetailsList = await db.Table<LibraryEntry>().ToListAsync();
                    }
                }
            }
            else
            {
                // Cache the local databases.
                mangaList = await db.Table<Manga>().ToListAsync();
                mangaDetailsList = await db.Table<LibraryEntry>().ToListAsync();
            }

            manualRefresh = false;
            if (mangaList is null)
            {
                Log.Error("[Library] Boot MangaList returned null");
                Globals.RaiseError("Fatal Error loading library: MangaList returned null");
                PrepareLabel.Text = "Error loading library.";
                return;
            }
            
            if (mangaDetailsList is null)
            {
                Log.Error("[Library] Boot LibraryDetailsList returned null");
                Globals.RaiseError("Fatal Error loading library: LibraryDetailsList returned null");
                PrepareLabel.Text = "Error loading library.";
                return;
            }
            
            PrepareLabel.IsVisible = false;
            
            // Render the library.

            foreach (var manga in mangaList)
            {
                var entry = mangaDetailsList.Find(x => x.MangaId == manga.Id);
                
                var preview = await Storage.TryGetMangaPreview(manga.Id, manga.CoverImageUrl);
                
                if (preview is not null)
                {
                    // Create image button
                    var button = new ImageButton();
                    button.Source = preview;
                    button.Clicked += (s, args) => OnMangaClicked(manga);
                    MangaGrid.Children.Add(button);
                }
                else
                {
                    // Create text button.
                    var button = new Button();
                    button.Text = manga.Title;
                    button.Clicked += (s, args) => OnMangaClicked(manga);
                    MangaGrid.Children.Add(button);
                }
            }

            if (MangaGrid.Children.Count == 0)
            {
                PrepareLabel.Text = "No manga available";
                PrepareLabel.IsVisible = false;
            }
            
        } 
        catch (Exception ex)
        {
            Log.Error("[Library] Boot " + ex.Message);
            PrepareLabel.Text = "Fatal Error loading library: " + ex.Message;
            PrepareLabel.IsVisible = true;
            manualRefresh = false;
        }
    }

    private async void OnMangaClicked(Manga manga)
    {
        try
        {
            Globals.PushPage(typeof(MangaDetails));
        }
        catch(Exception ex)
        {
            Log.Error("[Library] OnMangaClicked " + ex.Message);
        }
    }

    private async void RefreshManga()
    {
        try
        {
            RefreshButton.IsEnabled = false;
            manualRefresh = true;
            await Boot();
            RefreshButton.IsEnabled = true;
        }
        catch(Exception ex)
        {
            Log.Error("[Library] OnMangaClicked " + ex.Message);
            RefreshButton.IsEnabled = true;
        }
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        try
        {
            Globals.PushPage(typeof(Settings));
        } 
        catch (Exception ex)
        {
            Log.Error("[Library] OnSettingsClicked " + ex.Message);
        }
    }

    private void OnRefreshClicked(object? sender, EventArgs e)
    {
        RefreshManga();
    }
}