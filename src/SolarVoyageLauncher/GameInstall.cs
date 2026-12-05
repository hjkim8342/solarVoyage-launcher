using System.Diagnostics;
using System.Text.Json;

namespace SolarVoyageLauncher;

/// <summary>설치된 게임: 버전 확인 · 설치/업데이트 · 실행.</summary>
public static class GameInstall
{
    private sealed class State
    {
        public string Version { get; set; } = "";
        public string InstalledAt { get; set; } = "";
    }

    /// <summary>설치된 버전. 없거나 실행 파일이 사라졌으면 null.</summary>
    public static string? InstalledVersion()
    {
        try
        {
            if (!File.Exists(Paths.StateFile) || FindExecutable() == null)
                return null;
            var s = JsonSerializer.Deserialize<State>(File.ReadAllText(Paths.StateFile), Manifest.Json);
            return string.IsNullOrWhiteSpace(s?.Version) ? null : s.Version;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>게임 실행 파일 (macOS: SolarVoyage.app 안의 실행 파일, Windows: SolarVoyage.exe).</summary>
    public static string? FindExecutable()
    {
        if (!Directory.Exists(Paths.Game))
            return null;
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var app = Directory.EnumerateDirectories(Paths.Game, "*.app", SearchOption.AllDirectories).FirstOrDefault();
                if (app == null)
                    return null;
                // 실행 파일 이름은 Info.plist의 CFBundleExecutable (제품 이름이 바뀌어도 따라간다)
                var exe = Path.Combine(app, "Contents", "MacOS", BundleExecutable(app) ?? "SolarVoyage");
                return File.Exists(exe) ? exe : null;
            }
            return Directory.EnumerateFiles(Paths.Game, "SolarVoyage.exe", SearchOption.AllDirectories).FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static string? BundleExecutable(string app)
    {
        try
        {
            var doc = System.Xml.Linq.XDocument.Load(Path.Combine(app, "Contents", "Info.plist"));
            var keys = doc.Descendants("key").ToList();
            var key = keys.FirstOrDefault(k => k.Value == "CFBundleExecutable");
            return (key?.NextNode as System.Xml.Linq.XElement)?.Value;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 받기 → 체크섬 확인 → game.new에 풀기 → 기존 game과 바꾸기. 중간에 실패하거나 취소해도
    /// 기존 설치는 그대로 남는다 (바꾸기는 마지막에 폴더 이름만 바꾼다).
    /// </summary>
    public static async Task InstallAsync(GameInfo game, IProgress<DownloadProgress> download, Action<string> phase, CancellationToken ct)
    {
        var pkg = game.ForThisPlatform ?? throw new PlatformNotSupportedException("이 운영체제용 게임 파일이 없습니다.");
        // zip + 푼 파일 + 기존 설치를 잠깐 같이 둔다
        if (!Downloader.EnoughSpace(Paths.Root, pkg.Size * 3))
            throw new IOException($"저장 공간이 부족합니다. 약 {Format.Bytes(pkg.Size * 3)}가 필요합니다.");
        var zip = Path.Combine(Paths.Downloads, $"SolarVoyage-{game.Version}.zip");
        phase("받는 중");
        await Downloader.DownloadAsync(pkg, zip, download, ct);
        phase("설치하는 중");
        await Downloader.ExtractAsync(zip, Paths.GameNew, ct);
        ct.ThrowIfCancellationRequested();

        Downloader.TryDelete(Paths.GameOld);
        if (Directory.Exists(Paths.Game))
            Directory.Move(Paths.Game, Paths.GameOld);
        Directory.Move(Paths.GameNew, Paths.Game);
        Downloader.TryDelete(Paths.GameOld);
        Downloader.TryDelete(zip);
        File.WriteAllText(Paths.StateFile, JsonSerializer.Serialize(new State
        {
            Version = game.Version,
            InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
        }, Manifest.Json));
    }

    /// <summary>받다 만 파일 · 풀다 만 폴더 정리 (취소 · 실패 뒤).</summary>
    public static void CleanupPartial()
    {
        Downloader.TryDelete(Paths.GameNew);
        Downloader.TryDelete(Paths.Downloads);
        // 바꾸던 중 멈췄으면 (game 없음, game.old 있음) 되돌린다
        if (!Directory.Exists(Paths.Game) && Directory.Exists(Paths.GameOld))
        {
            try { Directory.Move(Paths.GameOld, Paths.Game); }
            catch { /* 다음 실행 때 다시 */ }
        }
    }

    public static Process Launch()
    {
        var exe = FindExecutable() ?? throw new FileNotFoundException("게임 파일을 찾지 못했습니다. 다시 설치해 주세요.");
        var psi = new ProcessStartInfo(exe)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false,
        };
        return Process.Start(psi) ?? throw new InvalidOperationException("게임을 실행하지 못했습니다.");
    }

    public static void OpenFolder()
    {
        Directory.CreateDirectory(Paths.Root);
        if (OperatingSystem.IsWindows())
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Paths.Root}\"") { UseShellExecute = true });
        else
            Process.Start("open", [Paths.Root]);
    }

    public static void OpenUrl(string url)
    {
        if (OperatingSystem.IsWindows())
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        else
            Process.Start("open", [url]);
    }
}

public static class Format
{
    public static string Bytes(double b) => b switch
    {
        >= 1L << 30 => $"{b / (1L << 30):0.0} GB",
        >= 1 << 20 => $"{b / (1 << 20):0} MB",
        >= 1 << 10 => $"{b / (1 << 10):0} KB",
        _ => $"{b:0} B",
    };

    public static string Duration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
            return "";
        var s = (int)Math.Ceiling(seconds);
        return s >= 3600 ? $"{s / 3600}시간 {s % 3600 / 60}분" : s >= 60 ? $"{s / 60}분 {s % 60}초" : $"{s}초";
    }
}
