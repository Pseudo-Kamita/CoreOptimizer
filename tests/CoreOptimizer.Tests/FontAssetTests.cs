using Xunit;

namespace CoreOptimizer.Tests;

public sealed class FontAssetTests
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

    [Fact]
    public void EmbeddedNanumSquareAcFonts_ExistWithValidTtfHeadersAndThemeReference()
    {
        string root = FindRepoRoot();
        string fontsDir = Path.Combine(root, "src", "CoreOptimizer.App", "Assets", "Fonts");

        foreach (string file in new[] { "NanumSquare_acR.ttf", "NanumSquare_acB.ttf", "NanumSquare_acEB.ttf" })
        {
            string fullPath = Path.Combine(fontsDir, file);
            Assert.True(File.Exists(fullPath), $"Missing font file: {fullPath}");
            byte[] header = new byte[4];
            using (var fs = File.OpenRead(fullPath))
            {
                int read = fs.Read(header, 0, 4);
                Assert.Equal(4, read);
            }
            Assert.Equal(new byte[] { 0x00, 0x01, 0x00, 0x00 }, header);
        }

        string themePath = Path.Combine(root, "src", "CoreOptimizer.App", "Resources", "Theme.xaml");
        string themeText = File.ReadAllText(themePath);
        Assert.Contains("Assets/Fonts/#NanumSquare_ac", themeText, StringComparison.Ordinal);
    }
}
