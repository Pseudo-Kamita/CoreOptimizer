using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace CoreOptimizer.Core.Services;

public enum UpdateCheckStatus
{
    Idle,
    Checking,
    UpToDate,
    UpdateAvailable,
    Error
}

public sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    string? LatestVersion = null,
    string? ReleasePageUrl = null,
    string? DirectDownloadUrl = null,
    string? ErrorMessage = null);

/// <summary>
/// Performs one-shot, strictly user-initiated checks against the public GitHub Releases API.
/// Never runs automatically or sends telemetry.
/// </summary>
public sealed class UpdateCheckService
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static readonly HashSet<string> AllowedGitHubHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
        "github-releases.githubusercontent.com"
    };

    public async Task<UpdateCheckResult> CheckLatestReleaseAsync(
        string owner,
        string repo,
        string currentVersion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repo))
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Invalid repository configuration.");
        }

        string url = $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/releases/latest";
        string cleanVer = NormalizeProductVersion(currentVersion);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            request.Headers.UserAgent.Clear();
            request.Headers.UserAgent.ParseAdd($"CoreOptimizer/{cleanVer}");

            using var response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Error,
                    ErrorMessage: $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})");
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseLatestReleaseJson(json, currentVersion);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Request timed out or was cancelled.");
        }
        catch (HttpRequestException ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: ex.Message);
        }
        catch (JsonException ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: ex.Message);
        }
    }

    public static UpdateCheckResult ParseLatestReleaseJson(string json, string currentVersion)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Empty response payload.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Unexpected JSON root.");
            }

            var root = document.RootElement;
            if (!root.TryGetProperty("tag_name", out var tagElement) ||
                tagElement.ValueKind != JsonValueKind.String)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Missing tag_name in release payload.");
            }

            string? tagName = tagElement.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(tagName) || !TryParseSemVer(tagName, out _))
            {
                return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: "Invalid version tag in release payload.");
            }

            string? htmlUrl = root.TryGetProperty("html_url", out var htmlElement) && htmlElement.ValueKind == JsonValueKind.String
                ? htmlElement.GetString()?.Trim()
                : null;
            string? safeReleasePageUrl = IsSafeGitHubHttpsUrl(htmlUrl) ? htmlUrl : null;

            string? safeDirectDownloadUrl = null;
            if (root.TryGetProperty("assets", out var assetsElement) && assetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsElement.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    string? assetName = asset.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                        ? nameEl.GetString()?.Trim()
                        : null;
                    string? downloadUrl = asset.TryGetProperty("browser_download_url", out var urlEl) && urlEl.ValueKind == JsonValueKind.String
                        ? urlEl.GetString()?.Trim()
                        : null;

                    if (!string.IsNullOrWhiteSpace(assetName) &&
                        assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        IsSafeGitHubHttpsUrl(downloadUrl))
                    {
                        safeDirectDownloadUrl = downloadUrl;
                        break;
                    }
                }
            }

            bool isNewer = IsNewerVersion(currentVersion, tagName);
            return new UpdateCheckResult(
                Status: isNewer ? UpdateCheckStatus.UpdateAvailable : UpdateCheckStatus.UpToDate,
                LatestVersion: tagName,
                ReleasePageUrl: safeReleasePageUrl,
                DirectDownloadUrl: safeDirectDownloadUrl,
                ErrorMessage: null);
        }
        catch (JsonException ex)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Error, ErrorMessage: ex.Message);
        }
    }

    public static bool TryParseSemVer(string? versionString, out Version? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(versionString))
        {
            return false;
        }

        string trimmed = versionString.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        int plusIndex = trimmed.IndexOf('+');
        if (plusIndex >= 0)
        {
            trimmed = trimmed[..plusIndex];
        }

        int dashIndex = trimmed.IndexOf('-');
        string corePart = dashIndex >= 0 ? trimmed[..dashIndex] : trimmed;

        if (!Version.TryParse(corePart, out var rawVersion))
        {
            return false;
        }

        parsed = new Version(
            rawVersion.Major,
            rawVersion.Minor,
            rawVersion.Build < 0 ? 0 : rawVersion.Build,
            rawVersion.Revision < 0 ? 0 : rawVersion.Revision);
        return true;
    }

    public static bool IsNewerVersion(string? currentVersion, string? latestVersion)
    {
        if (!TryParseSemVer(currentVersion, out var current) ||
            !TryParseSemVer(latestVersion, out var latest) ||
            current is null ||
            latest is null)
        {
            return false;
        }

        int cmp = latest.CompareTo(current);
        if (cmp != 0)
        {
            return cmp > 0;
        }

        bool currentIsPreRelease = HasPreReleaseSuffix(currentVersion);
        bool latestIsPreRelease = HasPreReleaseSuffix(latestVersion);
        return currentIsPreRelease && !latestIsPreRelease;
    }

    public static bool IsSafeGitHubHttpsUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            uri.IsUnc ||
            !uri.IsDefaultPort)
        {
            return false;
        }

        return AllowedGitHubHosts.Contains(uri.Host);
    }

    private static bool HasPreReleaseSuffix(string? versionString)
    {
        if (string.IsNullOrWhiteSpace(versionString))
        {
            return false;
        }

        string trimmed = versionString.Trim();
        int plusIndex = trimmed.IndexOf('+');
        if (plusIndex >= 0)
        {
            trimmed = trimmed[..plusIndex];
        }

        return trimmed.IndexOf('-') >= 0;
    }

    private static string NormalizeProductVersion(string? currentVersion)
    {
        if (string.IsNullOrWhiteSpace(currentVersion))
        {
            return "1.0.0";
        }

        string trimmed = currentVersion.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        foreach (char ch in trimmed)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == '_'))
            {
                return "1.0.0";
            }
        }

        return trimmed.Length > 0 ? trimmed : "1.0.0";
    }
}
