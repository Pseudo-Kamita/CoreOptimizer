using CoreOptimizer.Core.Services;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class UpdateCheckServiceTests
{
    [Theory]
    [InlineData("v1.0.2", "v1.0.3", true)]
    [InlineData("v1.0.3", "v1.0.4", true)]
    [InlineData("1.0.3", "v1.1.0", true)]
    [InlineData("v1.0.3", "v2.0.0", true)]
    [InlineData("v1.0.3", "v1.0.3", false)]
    [InlineData("v1.0.3", "1.0.3", false)]
    [InlineData("v1.0.3", "v1.0.2", false)]
    [InlineData("v1.0.3", "v1.0", false)]
    [InlineData("v1.0", "v1.0.0", false)]
    [InlineData("v1.0.3-beta.1", "v1.0.3", true)]
    [InlineData("v1.0.3", "v1.0.3-beta.1", false)]
    [InlineData("v1.0.3", "", false)]
    [InlineData("v1.0.3", "invalid-tag", false)]
    public void IsNewerVersionHandlesSemVerAndNormalization(string current, string latest, bool expected)
    {
        Assert.Equal(expected, UpdateCheckService.IsNewerVersion(current, latest));
    }

    [Theory]
    [InlineData("https://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.4", true)]
    [InlineData("https://objects.githubusercontent.com/assets/CoreOptimizer.exe", true)]
    [InlineData("https://release-assets.githubusercontent.com/assets/CoreOptimizer.exe", true)]
    [InlineData("https://github-releases.githubusercontent.com/assets/CoreOptimizer.exe", true)]
    [InlineData("http://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.4", false)]
    [InlineData("https://evil.example/github.com/CoreOptimizer.exe", false)]
    [InlineData("https://github.com:8443/Pseudo-Kamita/CoreOptimizer", false)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSafeGitHubHttpsUrlAllowsOnlyOfficialGitHubHttpsHosts(string? url, bool expected)
    {
        Assert.Equal(expected, UpdateCheckService.IsSafeGitHubHttpsUrl(url));
    }

    [Fact]
    public void ParseLatestReleaseJsonDetectsNewerVersionAndPrefersExeAsset()
    {
        const string json = """
            {
              "tag_name": "v1.0.4",
              "html_url": "https://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.4",
              "assets": [
                {
                  "name": "CoreOptimizer.exe.sha256",
                  "browser_download_url": "https://github.com/Pseudo-Kamita/CoreOptimizer/releases/download/v1.0.4/CoreOptimizer.exe.sha256"
                },
                {
                  "name": "CoreOptimizer.exe",
                  "browser_download_url": "https://github.com/Pseudo-Kamita/CoreOptimizer/releases/download/v1.0.4/CoreOptimizer.exe"
                }
              ]
            }
            """;

        var result = UpdateCheckService.ParseLatestReleaseJson(json, "v1.0.3");

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Equal("v1.0.4", result.LatestVersion);
        Assert.Equal("https://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.4", result.ReleasePageUrl);
        Assert.Equal("https://github.com/Pseudo-Kamita/CoreOptimizer/releases/download/v1.0.4/CoreOptimizer.exe", result.DirectDownloadUrl);
    }

    [Fact]
    public void ParseLatestReleaseJsonReturnsUpToDateWhenVersionsMatchOrOlder()
    {
        const string json = """
            {
              "tag_name": "v1.0.3",
              "html_url": "https://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.3",
              "assets": []
            }
            """;

        var same = UpdateCheckService.ParseLatestReleaseJson(json, "v1.0.3");
        Assert.Equal(UpdateCheckStatus.UpToDate, same.Status);
        Assert.Equal("v1.0.3", same.LatestVersion);

        var newerLocal = UpdateCheckService.ParseLatestReleaseJson(json, "v1.0.5");
        Assert.Equal(UpdateCheckStatus.UpToDate, newerLocal.Status);
    }

    [Fact]
    public void ParseLatestReleaseJsonRejectsUntrustedUrls()
    {
        const string json = """
            {
              "tag_name": "v1.0.9",
              "html_url": "http://github.com/Pseudo-Kamita/CoreOptimizer/releases/tag/v1.0.9",
              "assets": [
                {
                  "name": "CoreOptimizer.exe",
                  "browser_download_url": "https://evil.example/CoreOptimizer.exe"
                }
              ]
            }
            """;

        var result = UpdateCheckService.ParseLatestReleaseJson(json, "v1.0.3");

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Null(result.ReleasePageUrl);
        Assert.Null(result.DirectDownloadUrl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"tag_name\":\"invalid\"}")]
    public void ParseLatestReleaseJsonReturnsErrorOnMalformedOrInvalidPayload(string payload)
    {
        var result = UpdateCheckService.ParseLatestReleaseJson(payload, "v1.0.3");
        Assert.Equal(UpdateCheckStatus.Error, result.Status);
    }
}
