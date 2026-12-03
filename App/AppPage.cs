using Microsoft.Maui.Controls.Shapes;
using RakuHon.Pages.Settings;
using RakuHon.Services;

namespace RakuHon;

public class AppPage : ContentPage
{
    public bool IsLight => Application.Current?.RequestedTheme != AppTheme.Dark;
    public bool IsDark => !IsLight;

    /// Derived pages override this to repaint theme-dependent surfaces (e.g. Skia canvas).
    protected virtual void OnUiSettingsApplied() { }
    
    readonly Grid _root = new() { BackgroundColor = Colors.Transparent, SafeAreaEdges = SafeAreaEdges.None };
    readonly Grid _safe = new();
    readonly SwipeGestureRecognizer _swipeBack;
    View? _content;
    bool _wrapping;

    public bool AllowSwipeBack { get; set; } = true;
    protected Grid RootLayer => _root;

    public AppPage()
    {
        _swipeBack = new SwipeGestureRecognizer { Direction = SwipeDirection.Right, Threshold = 100 };
        _swipeBack.Swiped += async (_, _) => await GoBackAsync();

        ChildAdded += OnContentChildAdded;
        ApplyUiSettings();
        Database.Initialize();
        
        if (Application.Current != null)
        {
            Application.Current.RequestedThemeChanged += OnThemeChanged;
        }
    }

    void OnContentChildAdded(object? sender, ElementEventArgs e)
    {
        if (_wrapping || e.Element is not View view || ReferenceEquals(view, _root))
            return;

        _wrapping = true;
        Content = _root;
        if (_content is not null)
            _safe.Children.Remove(_content);
        _content = view;
        _safe.Children.Insert(0, view);
        _wrapping = false;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        UiSettings.Changed += ApplyUiSettings;
        if (Application.Current is { } app)
            app.RequestedThemeChanged += OnThemeChanged;
        ApplyUiSettings();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        UiSettings.Changed -= ApplyUiSettings;
        if (Application.Current is { } app)
            app.RequestedThemeChanged -= OnThemeChanged;
    }

    void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => ApplyUiSettings();

    void ApplyUiSettings()
    {
        bool light = Application.Current?.RequestedTheme == AppTheme.Light;

        Shell.SetPresentationMode(this, light
            ? PresentationMode.NotAnimated
            : PresentationMode.Animated);
        
        bool extend = UiSettings.ExtendBehindNotch;
        SafeAreaEdges = extend ? SafeAreaEdges.None : SafeAreaEdges.All;
        _safe.SafeAreaEdges = extend ? SafeAreaEdges.All : SafeAreaEdges.None;

        bool swipe = AllowSwipeBack
                     && UiSettings.SwipeBackGesture
                     && (DeviceInfo.Platform == DevicePlatform.Android || DeviceInfo.Platform == DevicePlatform.iOS)
                     && Application.Current?.RequestedTheme == AppTheme.Dark;

        if (swipe && !_root.GestureRecognizers.Contains(_swipeBack))
            _root.GestureRecognizers.Add(_swipeBack);
        else if (!swipe && _root.GestureRecognizers.Contains(_swipeBack))
            _root.GestureRecognizers.Remove(_swipeBack);
        
        if (IsLight && DeviceInfo.Current.Platform == DevicePlatform.Android)
        {
            var backButton = BuildBackButton();
            if (!_safe.Children.Contains(backButton))
            {
                _safe.Children.Add(backButton);
                _root.Children.Add(_safe);
            }
        }
        
        OnPropertyChanged(nameof(IsLight));
        OnPropertyChanged(nameof(IsDark));
        OnUiSettingsApplied();
    }

    async Task GoBackAsync()
    {
        if (Navigation.ModalStack.Count > 0)
            await Navigation.PopModalAsync();
        else if (Navigation.NavigationStack.Count > 1)
            await Navigation.PopAsync();
    }

    Border BuildBackButton()
    {
        var glyph = new Label
        {
            Text = "‹",
            FontSize = 26,
            FontFamily = "OpenSansSemibold",
            Margin = new Thickness(0, -4, 0, 0)
        };
        glyph.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#000000"), Color.FromArgb("#F5F5F7"));

        var button = new Border
        {
            Padding = new Thickness(20, 8),
            Margin = new Thickness(16),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.End,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 24 },
            Content = glyph
        };

        button.SetAppTheme(VisualElement.IsVisibleProperty, true, false);
        button.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#B3FFFFFF"), Color.FromArgb("#661E1E28"));
        button.SetAppTheme<Brush>(Border.StrokeProperty,
            new SolidColorBrush(Color.FromArgb("#40000000")),
            new SolidColorBrush(Color.FromArgb("#33FFFFFF")));

        SemanticProperties.SetDescription(button, "Go back");

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await GoBackAsync();
        button.GestureRecognizers.Add(tap);

        return button;
    }
}