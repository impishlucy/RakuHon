using Microsoft.Maui.Controls.Shapes;

namespace RakuHon;

public class AppPage : ContentPage
{
    // INSTANCE fields — never static. Each page owns its own tree.
    readonly Grid _root = new() { BackgroundColor = Colors.Transparent, SafeAreaEdges = SafeAreaEdges.None };
    readonly Grid _safe = new();
    readonly SwipeGestureRecognizer _swipeBack;

    View? _content;
    bool _wrapping;
    bool _backButtonAdded;

    internal Grid RootLayer => _root;

    public AppPage()
    {
        _swipeBack = new SwipeGestureRecognizer { Direction = SwipeDirection.Right, Threshold = 100 };
        _swipeBack.Swiped += async (_, _) => await GoBackAsync();

        // Build the tree ONCE, up front. This is what was missing.
        _root.Children.Add(_safe);

        ChildAdded += OnContentChildAdded;

        // No ApplyUiSettings() here — it calls a virtual method before
        // derived fields exist. OnAppearing handles it.
    }

    void OnContentChildAdded(object? sender, ElementEventArgs e)
    {
        if (_wrapping || e.Element is not View view || ReferenceEquals(view, _root))
            return;

        _wrapping = true;
        try
        {
            if (_content is not null && _safe.Children.Contains(_content))
                _safe.Children.Remove(_content);

            // Install the wrapper FIRST. Changing Content detaches the previous
            // Content and nulls its Parent — doing that AFTER parenting the view
            // to _safe tears the view straight back out of the tree.
            if (!ReferenceEquals(Content, _root))
                Content = _root;

            _content = view;
            _safe.Children.Insert(0, view);
        }
        finally
        {
            _wrapping = false;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SettingsService.UIChanged += ApplyUiSettings;

        if (Application.Current is { } app)
            app.RequestedThemeChanged += OnThemeChanged;

        ApplyUiSettings();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        SettingsService.UIChanged -= ApplyUiSettings;

        if (Application.Current is { } app)
            app.RequestedThemeChanged -= OnThemeChanged;
    }

    /// Derived pages override this to repaint theme-dependent surfaces (e.g. Skia canvas).
    protected virtual void OnUiSettingsApplied() { }

    void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => ApplyUiSettings();

    void ApplyUiSettings()
    {
        bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;

        Shell.SetPresentationMode(this, dark
            ? PresentationMode.Animated
            : PresentationMode.NotAnimated);

        bool extend = SettingsService.ExtendBehindNotch;
        SafeAreaEdges = extend ? SafeAreaEdges.None : SafeAreaEdges.All;
        _safe.SafeAreaEdges = extend ? SafeAreaEdges.All : SafeAreaEdges.None;

        bool swipe = SettingsService.AllowSwipeBack && dark
                     && (DeviceInfo.Platform == DevicePlatform.Android || DeviceInfo.Platform == DevicePlatform.iOS);

        bool has = _root.GestureRecognizers.Contains(_swipeBack);
        if (swipe && !has) _root.GestureRecognizers.Add(_swipeBack);
        else if (!swipe && has) _root.GestureRecognizers.Remove(_swipeBack);

        OnUiSettingsApplied();
    }

    async Task GoBackAsync()
    {
        Globals.ChangePage(null, false, true);
    }

    /// Adds the floating back button as an overlay on top of the content.
    public void CreateBackButton()
    {
        if (_backButtonAdded) return;
        _backButtonAdded = true;
        _root.Children.Add(BuildBackButton());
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