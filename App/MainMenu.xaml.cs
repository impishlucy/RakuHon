namespace RakuHon;

public partial class MainMenu
{
    public MainMenu()
    {
        InitializeComponent();
    }

    void OnMenuClicked(object? sender, EventArgs e)
    {
        if (Shell.Current is { } shell)
            shell.FlyoutIsPresented = true;
    }
}