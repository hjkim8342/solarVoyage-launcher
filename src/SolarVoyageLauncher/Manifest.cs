using System.Net.Http.Headers;
using System.Text.Json;

namespace SolarVoyageLauncher;

/// <summary>
/// 배포 정보: 공개 저장소 hjkim8342/solarVoyage-launcher 의 manifest.json.
/// 게임 · 런처를 새로 올릴 때마다 배포 스크립트가 고쳐서 푸시한다.
/// </summary>
public sealed class Manifest
{
    public const string Url = "https://raw.githubusercontent.com/hjkim8342/solarVoyage-launcher/main/manifest.json";
    public const string ReleasesPage = "https://github.com/hjkim8342/solarVoyage-launcher/releases";

    public GameInfo Game { get; set; } = new();
    public LauncherInfo Launcher { get; set; } = new();
    /// <summary>최근 버전부터 업데이트 소식.</summary>
    public List<ReleaseNote> History { get; set; } = new();

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SolarVoyageLauncher", SelfUpdater.CurrentVersion.ToString(3)));
        return http;
    }

    /// <summary>GitHub API로 읽으면 방금 올린 버전도 바로 보인다 (raw 주소는 CDN이 5분까지 캐시한다).</summary>
    public const string ApiUrl = "https://api.github.com/repos/hjkim8342/solarVoyage-launcher/contents/manifest.json?ref=main";

    public static async Task<Manifest> FetchAsync(CancellationToken ct)
    {
        using var http = NewClient(TimeSpan.FromSeconds(15));
        string text;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, ApiUrl);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.raw+json"));
            using var resp = await http.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();
            text = await resp.Content.ReadAsStringAsync(ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // API 한도(시간당 60번)를 넘었거나 막혔으면 raw 주소로
            text = await http.GetStringAsync(Url, ct);
        }
        return JsonSerializer.Deserialize<Manifest>(text, Json) ?? throw new InvalidDataException("manifest.json을 읽지 못했습니다");
    }
}

public sealed class GameInfo
{
    public string Version { get; set; } = "";
    public string Date { get; set; } = "";
    public Package? Mac { get; set; }
    public Package? Windows { get; set; }
    public Package? ForThisPlatform => OperatingSystem.IsWindows() ? Windows : OperatingSystem.IsMacOS() ? Mac : null;
}

public sealed class LauncherInfo
{
    public string Version { get; set; } = "";
    public Package? Mac { get; set; }
    public Package? Windows { get; set; }
    public Package? ForThisPlatform => OperatingSystem.IsWindows() ? Windows : OperatingSystem.IsMacOS() ? Mac : null;
}

public sealed class Package
{
    public string Url { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
}

public sealed class ReleaseNote
{
    public string Version { get; set; } = "";
    public string Date { get; set; } = "";
    public List<string> Notes { get; set; } = new();
}

public static class Versions
{
    public static Version Parse(string? s) =>
        System.Version.TryParse((s ?? "").Trim().TrimStart('v'), out var v) ? v : new Version(0, 0, 0);

    public static bool IsNewer(string? candidate, string? current) => Parse(candidate) > Parse(current);
}
