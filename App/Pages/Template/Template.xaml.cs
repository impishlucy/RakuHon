namespace RakuHon;

public partial class Template
{
    public Template()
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
            Log.Error("[Template] Boot failed: " + ex.Message);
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