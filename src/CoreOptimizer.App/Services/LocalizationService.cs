using System.Windows;

namespace CoreOptimizer.App.Services;

public static class LocalizationService
{
    private const string Prefix = "Resources/Strings.";

    public static string CurrentLanguage { get; private set; } = "ko";

    public static event Action? LanguageChanged;

    public static void ApplyLanguage(string languageCode)
    {
        string normalized = string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : "ko";

        CurrentLanguage = normalized;

        if (System.Windows.Application.Current is null)
        {
            return;
        }

        var merged = System.Windows.Application.Current.Resources.MergedDictionaries;
        ResourceDictionary? existing = merged.FirstOrDefault(d =>
            d.Source is not null &&
            d.Source.OriginalString.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));

        var nextDict = new ResourceDictionary
        {
            Source = new Uri($"{Prefix}{normalized}.xaml", UriKind.Relative)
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

        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        if (System.Windows.Application.Current?.TryFindResource(key) is string value)
        {
            return value;
        }
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string template = Get(key);
        return string.Format(template, args);
    }
}
