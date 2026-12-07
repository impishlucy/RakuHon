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

    void OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= OnLoaded;
        if (SettingsService.Theme == AppTheme.Light)
        {
            CreateBackButton();
        }
        
        Task.Run(Boot);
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