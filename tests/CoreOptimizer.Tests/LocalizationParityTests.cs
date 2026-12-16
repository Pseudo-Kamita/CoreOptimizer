using System.Xml.Linq;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class LocalizationParityTests
{
    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "CoreOptimizer.sln")))
            {
                return dir;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new DirectoryNotFoundException("Could not locate CoreOptimizer.sln from test base directory.");
    }

    private static Dictionary<string, string> LoadStringKeys(string xamlPath)
    {
        XDocument doc = XDocument.Load(xamlPath);
        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var el in doc.Root?.Elements() ?? Enumerable.Empty<XElement>())
        {
            string? key = el.Attribute(xNs + "Key")?.Value;
            if (!string.IsNullOrEmpty(key))
            {
                dict[key] = el.Value;
            }
        }
        return dict;
    }

    [Fact]
    public void KoreanAndEnglishDictionaries_HaveExactKeyParityAndDeveloperNames()
    {
        string root = FindRepoRoot();
        string koPath = Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.ko.xaml");
        string enPath = Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Strings.en.xaml");

        Assert.True(File.Exists(koPath));
        Assert.True(File.Exists(enPath));

        var ko = LoadStringKeys(koPath);
        var en = LoadStringKeys(enPath);

        var missingInEn = ko.Keys.Except(en.Keys).ToList();
        var missingInKo = en.Keys.Except(ko.Keys).ToList();

        Assert.True(missingInEn.Count == 0, "Missing keys in Strings.en.xaml: " + string.Join(", ", missingInEn));
        Assert.True(missingInKo.Count == 0, "Missing keys in Strings.ko.xaml: " + string.Join(", ", missingInKo));

        Assert.Equal("Dongwook", ko["DevFullName"]);
        Assert.Equal("Dongwook", en["DevFullName"]);

        foreach (var kvp in ko)
        {
            Assert.False(string.IsNullOrWhiteSpace(kvp.Value), $"Empty Korean value for key: {kvp.Key}");
        }
        foreach (var kvp in en)
        {
            Assert.False(string.IsNullOrWhiteSpace(kvp.Value), $"Empty English value for key: {kvp.Key}");
        }
    }
}
