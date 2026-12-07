namespace RakuHon;

public partial class ModernReader
{
    public ModernReader()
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