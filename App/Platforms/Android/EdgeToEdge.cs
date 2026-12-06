using Android.Views;
using AndroidX.Core.View;

namespace RakuHon;

/// <summary>
/// Provides Android window configuration helpers for enabling edge-to-edge display behavior.
/// </summary>
public static class EdgeToEdge
{
    /// <summary>
    /// Applies edge-to-edge window configuration to the specified Android activity, including display cutout behavior and system bar appearance based on current application settings and theme.
    /// </summary>
    /// <param name="activity">The Android activity whose window should be configured.</param>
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