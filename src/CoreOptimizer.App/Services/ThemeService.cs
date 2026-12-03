using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using CoreOptimizer.Core.Models;
using Microsoft.Win32;

namespace CoreOptimizer.App.Services;

public static class ThemeService
{
    private const string LightUri = "Resources/Colors.Light.xaml";
    private const string DarkUri = "Resources/Colors.Dark.xaml";
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static bool _systemEventsHooked;

    public static AppThemePreference CurrentPreference { get; private set; } = AppThemePreference.System;
    public static bool IsCurrentlyDark { get; private set; }
    public static int CurrentUiScalePercent { get; private set; } = 100;

    public static event Action? ThemeChanged;
    public static event Action? UiScaleChanged;

    public static void ApplyUiScale(int percent)
    {
        int clamped = Math.Clamp(percent, 80, 120);
        CurrentUiScalePercent = clamped;

        if (System.Windows.Application.Current is null)
        {
            return;
        }

        double s = clamped / 100.0;
        var res = System.Windows.Application.Current.Resources;
        res["FontSizeXs"] = Math.Round(11.0 * s, 1);
        res["FontSizeSm"] = Math.Round(12.5 * s, 1);
        res["FontSizeBase"] = Math.Round(13.5 * s, 1);
        res["FontSizeMd"] = Math.Round(14.5 * s, 1);
        res["FontSizeTab"] = Math.Round(15.5 * s, 1);
        res["FontSizeLg"] = Math.Round(16.0 * s, 1);
        res["FontSizeHeader"] = Math.Round(18.5 * s, 1);
        res["FontSizeHero"] = Math.Round(23.0 * s, 1);
        res["FontSizeBrand"] = Math.Round(24.0 * s, 1);
        res["LineHeightBody"] = Math.Round(23.0 * s, 1);

        UiScaleChanged?.Invoke();
    }

    public static void ApplyTheme(AppThemePreference preference)
    {
        CurrentPreference = preference;
        EnsureSystemThemeListener();

        bool useDark = preference switch
        {
            AppThemePreference.Dark => true,
            AppThemePreference.Light => false,
            _ => !IsWindowsLightThemeEnabled()
        };

        IsCurrentlyDark = useDark;

        if (System.Windows.Application.Current is null)
        {
            return;
        }

        string targetUri = useDark ? DarkUri : LightUri;
        var merged = System.Windows.Application.Current.Resources.MergedDictionaries;
        ResourceDictionary? existing = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("Colors.Light.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("Colors.Dark.xaml", StringComparison.OrdinalIgnoreCase)));

        var nextDict = new ResourceDictionary
        {
            Source = new Uri(targetUri, UriKind.Relative)
        };

        if (existing is not null)
        {
            int idx = merged.IndexOf(existing);
            merged[idx] = nextDict;
        }
        else
        {
            merged.Add(nextDict);
        }

        foreach (Window win in System.Windows.Application.Current.Windows)
        {
            ApplyTitleBarTheme(win);
        }

        ThemeChanged?.Invoke();
    }

    public static void ApplyTitleBarTheme(Window window)
    {
        try
        {
            var helper = new WindowInteropHelper(window);
            if (helper.Handle == IntPtr.Zero)
            {
                return;
            }

            int useDark = IsCurrentlyDark ? 1 : 0;
            if (DwmSetWindowAttribute(helper.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(helper.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
            }
        }
        catch
        {
            // Ignore on legacy Windows builds where DWM dark titlebar is unavailable
        }
    }

    public static bool IsWindowsLightThemeEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                writable: false);
            object? val = key?.GetValue("AppsUseLightTheme");
            if (val is int intVal)
            {
                return intVal != 0;
            }
        }
        catch
        {
            // Default to Light if registry cannot be queried
        }
        return true;
    }

    private static void EnsureSystemThemeListener()
    {
        if (_systemEventsHooked) return;
        _systemEventsHooked = true;

        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General &&
                CurrentPreference == AppThemePreference.System)
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                    ApplyTheme(AppThemePreference.System));
            }
        };
    }
}
