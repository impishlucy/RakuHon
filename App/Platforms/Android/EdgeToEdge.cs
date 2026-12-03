using Android.Views;
using AndroidX.Core.View;
using RakuHon.Pages.Settings;

namespace RakuHon;

public static class EdgeToEdge
{
    public static void Apply(Android.App.Activity activity)
    {
        var window = activity.Window;
        if (window is null)
            return;

        bool extend = SettingsService.ExtendBehindNotch;
        WindowCompat.SetDecorFitsSystemWindows(window, !extend);

        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            var attrs = window.Attributes;
            attrs?.LayoutInDisplayCutoutMode = extend
                ? (OperatingSystem.IsAndroidVersionAtLeast(30)
                    ? LayoutInDisplayCutoutMode.Always
                    : LayoutInDisplayCutoutMode.ShortEdges)
                : LayoutInDisplayCutoutMode.Default;
            window.Attributes = attrs;
        }

        var controller = WindowCompat.GetInsetsController(window, window.DecorView);
        bool light = Application.Current?.RequestedTheme == AppTheme.Light;
        controller?.AppearanceLightStatusBars = light;
        controller?.AppearanceLightNavigationBars = light;
    }
}