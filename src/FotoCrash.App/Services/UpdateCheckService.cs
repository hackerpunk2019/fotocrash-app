using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using FotoCrash.App.Helpers;

namespace FotoCrash.App.Services;

/// <summary>
/// Controlla l'ultima release GitHub (portable ZIP/RAR) senza installare nulla.
/// </summary>
public static class UpdateCheckService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PhotoCrash/" + AppInfo.Version);
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return c;
    }

    public sealed record Result(bool UpdateAvailable, string LatestTag, string LatestLabel, string ReleasesUrl);

    public static async Task<Result?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            const string api = "https://api.github.com/repos/hackerpunk2019/fotocrash-app/releases/latest";
            using var resp = await Http.GetAsync(api, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return null;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? string.Empty : string.Empty;
            var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag;
            if (string.IsNullOrWhiteSpace(tag))
                return null;

            var latest = ParseVersion(tag);
            var current = ParseVersion(AppInfo.Version);
            var available = latest is not null && current is not null && latest > current;
            return new Result(available, tag.Trim(), string.IsNullOrWhiteSpace(name) ? tag : name.Trim(), AppInfo.ReleasesUrl);
        }
        catch
        {
            return null;
        }
    }

    private static Version? ParseVersion(string raw)
    {
        var m = Regex.Match(raw ?? string.Empty, @"(\d+)(?:\.(\d+))?(?:\.(\d+))?");
        if (!m.Success)
            return null;
        var major = int.Parse(m.Groups[1].Value);
        var minor = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
        var build = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
        return new Version(major, minor, build);
    }
}
