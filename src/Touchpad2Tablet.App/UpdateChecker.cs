using System.Net.Http;
using System.Reflection;
using Touchpad2Tablet.Core.Update;

namespace Touchpad2Tablet.App;

/// <summary>What the update check found, or why it could not check.</summary>
internal sealed record UpdateCheckResult(bool HasNewer, string? Tag, string? Url, string? Error);

/// <summary>
/// Asks GitHub for the newest published release, only when the user asks (no background polling).
///
/// It deliberately does not use the REST API: api.github.com allows 60 anonymous requests per hour per IP,
/// and a household that has been browsing GitHub will hit HTTP 403 - which is exactly what happened the
/// first time this was written. Requesting /releases/latest and reading the redirect's Location header has
/// no such quota and returns the tag directly.
/// </summary>
internal static class UpdateChecker
{
    private const string LatestReleasePage = "https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest";

    /// <summary>The version this process is running, e.g. "1.1.1".</summary>
    public static string CurrentVersionString =>
        ReleaseVersion.Format(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    public static async Task<UpdateCheckResult> CheckAsync(CancellationToken token)
    {
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"Touchpad2Tablet/{CurrentVersionString}");

            using var response = await http.GetAsync(LatestReleasePage, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);

            // A redirect to .../releases/tag/<tag> names the newest release. No redirect means GitHub served
            // the page itself, which happens when the repository has no published releases yet.
            var tag = ExtractTag(response.Headers.Location?.ToString());
            if (tag is null)
            {
                return response.IsSuccessStatusCode
                    ? new UpdateCheckResult(false, null, LatestReleasePage, null)
                    : new UpdateCheckResult(false, null, null, $"HTTP {(int)response.StatusCode}");
            }

            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
            return new UpdateCheckResult(ReleaseVersion.IsNewer(tag, current), tag,
                $"https://github.com/ShakeCrane/Touchpad2Tablet/releases/tag/{tag}", null);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, null, null, ex.Message);
        }
    }

    /// <summary>Pulls the tag out of ".../releases/tag/v1.2.3".</summary>
    internal static string? ExtractTag(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
            return null;

        const string marker = "/releases/tag/";
        var index = location.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return null;

        var tag = location[(index + marker.Length)..].Trim('/');
        var query = tag.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
            tag = tag[..query];

        return string.IsNullOrWhiteSpace(tag) ? null : tag;
    }
}
