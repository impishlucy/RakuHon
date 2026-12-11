using System.Globalization;
namespace RakuHon;

public partial class Library
{
    private List<Manga>? mangaList;
    private List<LibraryEntry>? mangaDetailsList;
    private bool manualRefresh;

    // Only the cards we created, so a refresh never touches XAML-declared children.
    private readonly List<View> _cards = new();

    public Library()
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
            Log.Error("[Library] OnLoaded failed: " + ex.Message);
        }
    }

    async Task Boot()
    {
        bool isOnline;
        try
        {
            Log.Info("[Library] Booting Library page...");
            if (Connectivity.NetworkAccess is NetworkAccess.Internet)
            {
                Log.Info("[Library] Network access is available.");
                var api = await ApiClient.TestApi(SettingsService.ServerUrl);

                if (string.IsNullOrEmpty(api))
                {
                    Log.Error("[Library] No API found, maybe offline.");
                    isOnline = false;
                    goto Finished;
                }

                Log.Info("[Library] API found, proceeding with login attempt.");
                var result = await ApiClient.TryAutoLoginAsync();

                if (result.Error is not null && !string.IsNullOrEmpty(result.Error.Message))
                {
                    Log.Info("[Library] Login result: " + result.Error?.Message);
                    if (result.Error?.Message == "Account not found." || result.Error?.Message == "NotFound")
                    {
                        Globals.LogoutUser();
                        Globals.SetPage(new SetupAccount());
                        await Task.Delay(1000);
                        Log.Error("Account not found");
                        Globals.RaiseError("Account not found, please re-register your account.");
                        return;
                    }
                    isOnline = false;
                }
                else
                {
                    isOnline = true;
                }
            }
            else
            {
                isOnline = false;
            }

            Finished:

            Log.Info("[Library] Testing finished, setting up Entries.");

            var anilistToken = await SecStorage.GetAniListTokenAsync();
            if (!string.IsNullOrEmpty(anilistToken))
                await AniListService.GetClientAsync();

            var db = await Database.GetConnectionAsync();

            if (isOnline)
            {
                Log.Info("[Library] Trying to update local database.");
                // Try to update the local database (if outdated)
                if (DateTime.UtcNow - SettingsService.MangaDatabaseLastUpdated
                    > TimeSpan.FromMinutes(SettingsService.MangaDatabaseUpdateInterval) || manualRefresh)
                {
                    Log.Info("[Library] Updating local database.");
                    var downloadedMangaList = await ApiClient.GetLibraryAsync();
                    if (downloadedMangaList.Count > 0)
                    {
                        mangaList = downloadedMangaList;
                        await db.DeleteAllAsync<Manga>();
                        await db.InsertAllAsync(mangaList);
                        Log.Info("[Library] Local database updated.");
                    }
                    else
                    {
                        // Revert to the cached data.
                        mangaList = await db.Table<Manga>().ToListAsync();
                        Log.Info("[Library] Local database reverted to cached data.");
                    }

                    var downloadedMangaDetailsList = await ApiClient.GetLibraryEntriesAsync();
                    if (downloadedMangaDetailsList.Count > 0)
                    {
                        mangaDetailsList = downloadedMangaDetailsList;
                        await db.DeleteAllAsync<LibraryEntry>();
                        await db.InsertAllAsync(mangaDetailsList);
                        Log.Info("[Library] Local database entries updated.");
                    }
                    else
                    {
                        // Revert to the cached data.
                        mangaDetailsList = await db.Table<LibraryEntry>().ToListAsync();
                        Log.Info("[Library] Local database entries reverted to cached data.");
                    }
                }
            }
            else
            {
                // Cache the local databases.
                mangaList = await db.Table<Manga>().ToListAsync();
                mangaDetailsList = await db.Table<LibraryEntry>().ToListAsync();
                Log.Info("[Library] Local database cached.");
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
            Log.Info("[Library] Local database cached, building Buttons.");

            // Render the library.

            // Measure the page width, not the grid width (grid is empty + centered = padding only)
            var screenWidth = DeviceDisplay.MainDisplayInfo.Width / DeviceDisplay.MainDisplayInfo.Density;
            var availableWidth = Width > 0 ? Width : screenWidth;
            
            availableWidth -= 4;
            
            MangaGrid.WidthRequest = availableWidth - MangaGrid.Padding.HorizontalThickness;
            
            const double itemHeight = 250;
            const double targetAspect = 0.77;
            const double targetCardWidth = itemHeight * targetAspect;
            const double spacing = 8;

            // Calculate how many cards fit: (availableWidth + spacing) / (cardWidth + spacing)
            var columns = Math.Max(1, (int)((availableWidth + spacing) / (targetCardWidth + spacing)));
            var cardWidth = (availableWidth - ((columns - 1) * spacing)) / columns;

            Log.Info($"[Library] Layout: width={availableWidth:F0}, card={cardWidth:F0}x{itemHeight:F0}, columns={columns}");

            // Drop the previous render, then rebuild the definition collections from scratch.
            foreach (var old in _cards)
                MangaGrid.Children.Remove(old);
            _cards.Clear();

            MangaGrid.RowDefinitions.Clear();
            MangaGrid.ColumnDefinitions.Clear();
            MangaGrid.ColumnSpacing = spacing;
            MangaGrid.RowSpacing = spacing;

            // Absolute, not Star. Star splits the full width and discards cardWidth.
            for (var c = 0; c < columns; c++)
                MangaGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(cardWidth)));

            var index = 0;

            foreach (var manga in mangaList)
            {
                Log.Info($"[Library] Building button for {manga.Title}.");
                var entry = mangaDetailsList.Find(x => x.MangaId == manga.Id);

                var preview = await Storage.TryGetMangaPreview(manga.Id, manga.CoverImageUrl);

                var chapterRead = entry is not null && entry.CurrentChapter > 0
                    ? entry.CurrentChapter.ToString(CultureInfo.InvariantCulture)
                    : "0";
                chapterRead += "/" + manga.TotalChapters.ToString(CultureInfo.InvariantCulture);

                // Empty preview -> text button, non-empty -> image button
                View card = string.IsNullOrEmpty(preview)
                    ? CreateNormalButton(manga.Title, chapterRead, manga, cardWidth, itemHeight)
                    : CreateImageButton(preview, chapterRead, manga, cardWidth, itemHeight);
                
                var row = index / columns;
                var column = index % columns;

                // Rows only exist once something needs them.
                while (MangaGrid.RowDefinitions.Count <= row)
                    MangaGrid.RowDefinitions.Add(new RowDefinition(new GridLength(itemHeight)));

                Grid.SetRow(card, row);
                Grid.SetColumn(card, column);

                MangaGrid.Children.Add(card);
                _cards.Add(card);

                index++;
            }

            if (_cards.Count == 0)
            {
                PrepareLabel.Text = "No manga available";
                PrepareLabel.IsVisible = true;
                Log.Info("[Library] No manga available.");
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

    private async void RefreshManga()
    {
        try
        {
            RefreshButton.IsEnabled = false;
            manualRefresh = true;
            await Boot();
            RefreshButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            Log.Error("[Library] OnMangaClicked " + ex.Message);
            RefreshButton.IsEnabled = true;
        }
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        try
        {
            Globals.PushPage(new Settings());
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

    // Pulls a style out of Resources/Styles with type checking.
    private static Style? StyleFor(string key, Type target)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) != true || value is not Style style)
        {
            Log.Error($"[Library] Style '{key}' is missing or is not a Style.");
            return null;
        }

        if (!style.TargetType.IsAssignableFrom(target))
        {
            Log.Error($"[Library] Style '{key}' targets {style.TargetType.Name}, cannot apply to {target.Name}.");
            return null;
        }

        return style;
    }

    public static View CreateImageButton(string imagePath, string chapterText, Manga manga, double width, double height)
    {
        // Fixed-size card. Single implicit cell: image fills it, label overlays the bottom.
        var container = new Grid
        {
            Style = StyleFor("MangaGrid", typeof(Grid)),
            WidthRequest = width,
            HeightRequest = height,
            Padding = new Thickness(0),
            VerticalOptions = LayoutOptions.Fill,
            HorizontalOptions = LayoutOptions.Fill
        };

        var image = new ImageButton
        {
            Source = imagePath,
            Style = StyleFor("MangaImageButton", typeof(ImageButton)),
            InputTransparent = true,
            Padding = new Thickness(0),
            Aspect = Aspect.AspectFill,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };

        var label = new Label
        {
            Text = chapterText,
            Style = StyleFor("MangaText", typeof(Label)),
            InputTransparent = true,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
        };
        
        var chip = new Border
        {
            Style = StyleFor("MangaChip", typeof(Border)),
            Content = label,
            InputTransparent = true
        };

        // Same cell. Added second => drawn on top of the image.
        container.Children.Add(image);
        container.Children.Add(chip);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, e) => Globals.PushPage(new MangaDetails(manga));
        container.GestureRecognizers.Add(tap);

        return container;
    }

    public static View CreateNormalButton(string title, string chapterText, Manga manga, double width, double height)
    {
        // Fixed-size card. Single implicit cell: button fills it, labels overlay top and bottom.
        var container = new Grid
        {
            Style = StyleFor("MangaGrid", typeof(Grid)),
            WidthRequest = width,
            HeightRequest = height,
            Padding = new Thickness(0),
            VerticalOptions = LayoutOptions.Fill,
            HorizontalOptions = LayoutOptions.Fill
        };

        var button = new Button
        {
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Padding = new Thickness(0),
            InputTransparent = true,
            Style = StyleFor("MangaButton", typeof(Button))
        };

        var titleLabel = new Label
        {
            Text = title,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            InputTransparent = true,
            Style = StyleFor("MangaText", typeof(Label)),
            HorizontalOptions = LayoutOptions.Fill,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Start,
            VerticalTextAlignment = TextAlignment.Start,
            Margin = new Thickness(5)
        };

        var chapterLabel = new Label
        {
            Text = chapterText,
            InputTransparent = true,
            Style = StyleFor("MangaText", typeof(Label)),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
        };
        
        var chip = new Border
        {
            Style = StyleFor("MangaChip", typeof(Border)),
            Content = chapterLabel,
            InputTransparent = true
        };

        // Same cell. Z-order = add order: button bottom, then title, then chapter on top.
        container.Children.Add(button);
        container.Children.Add(titleLabel);
        container.Children.Add(chip);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, e) => Globals.PushPage(new MangaDetails(manga));
        container.GestureRecognizers.Add(tap);

        return container;
    }
}