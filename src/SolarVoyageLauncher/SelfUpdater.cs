using System.Diagnostics;
using System.Reflection;

namespace SolarVoyageLauncher;

/// <summary>
/// 런처 자신의 업데이트. manifest의 launcher.version이 더 높으면 새 런처를 받아 바꾸고 다시 켠다.
///   Windows: 실행 중인 exe는 지울 수 없지만 이름은 바꿀 수 있다 → .old로 바꾸고 새 exe를 넣는다 (.old는 다음 실행 때 지움).
///   macOS:   런처가 꺼진 뒤 작은 셸 스크립트가 .app 번들을 통째로 바꾸고 다시 연다.
/// </summary>
public static class SelfUpdater
{
    public static Version CurrentVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : new Version(1, 0, 0);

    public static void CleanupAfterUpdate()
    {
        var exe = Environment.ProcessPath;
        if (exe != null)
            Downloader.TryDelete(exe + ".old");
        Downloader.TryDelete(Path.Combine(Paths.Root, "launcher.new"));
        Downloader.TryDelete(Path.Combine(Paths.Root, "launcher-update.zip"));
    }

    /// <summary>macOS: 지금 실행 중인 런처 .app 번들 경로 (개발 중 dotnet run이면 null).</summary>
    public static string? MacBundle()
    {
        var dir = Path.GetDirectoryName(Environment.ProcessPath);
        while (dir != null && !dir.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            dir = Path.GetDirectoryName(dir);
        return dir;
    }

    /// <summary>이 자리에서 스스로 바꿀 수 있는지 (번들 · exe가 있고 그 폴더에 쓸 수 있는지).</summary>
    public static bool CanUpdateInPlace()
    {
        try
        {
            var target = SelfInstaller.Installed ?? (OperatingSystem.IsMacOS() ? MacBundle() : Environment.ProcessPath);
            if (target == null)
                return false;
            var parent = Path.GetDirectoryName(target)!;
            var probe = Path.Combine(parent, $".svl-write-test-{Environment.ProcessId}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <returns>true면 새 런처를 띄웠으니 지금 런처를 끄면 된다.</returns>
    public static async Task<bool> UpdateAsync(LauncherInfo info, IProgress<DownloadProgress> progress, CancellationToken ct)
    {
        var pkg = info.ForThisPlatform ?? throw new PlatformNotSupportedException("이 운영체제용 런처가 없습니다.");
        var zip = Path.Combine(Paths.Root, "launcher-update.zip");
        var dir = Path.Combine(Paths.Root, "launcher.new");
        await Downloader.DownloadAsync(pkg, zip, progress, ct);
        await Downloader.ExtractAsync(zip, dir, ct);
        Downloader.TryDelete(zip);

        if (OperatingSystem.IsWindows())
        {
            var current = SelfInstaller.Installed ?? Environment.ProcessPath!;
            var fresh = Directory.EnumerateFiles(dir, "SolarVoyageLauncher.exe", SearchOption.AllDirectories).FirstOrDefault()
                        ?? throw new FileNotFoundException("새 런처 파일이 없습니다.");
            File.Move(current, current + ".old", overwrite: true);
            File.Copy(fresh, current, overwrite: true);
            Process.Start(new ProcessStartInfo(current) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(current)! });
            return true;
        }

        if (OperatingSystem.IsMacOS())
        {
            var bundle = SelfInstaller.Installed ?? MacBundle() ?? throw new InvalidOperationException("런처 앱 위치를 찾지 못했습니다.");
            var fresh = Directory.EnumerateDirectories(dir, "*.app", SearchOption.TopDirectoryOnly).FirstOrDefault()
                        ?? throw new FileNotFoundException("새 런처 앱이 없습니다.");
            // 새 앱 이름(제목이 바뀌었으면 새 이름)으로 같은 폴더에 넣는다
            var target = Path.Combine(Path.GetDirectoryName(bundle)!, Path.GetFileName(fresh));
            // 런처가 꺼질 때까지 기다렸다가 번들을 바꾸고 다시 연다.
            const string script = """
                while kill -0 "$1" 2>/dev/null; do sleep 0.2; done
                rm -rf "$2" && rm -rf "$5" && mv "$3" "$5" && xattr -dr com.apple.quarantine "$5" 2>/dev/null
                rm -rf "$4"
                open "$5"
                """;
            var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add(script);
            psi.ArgumentList.Add("svl-update");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            psi.ArgumentList.Add(bundle);
            psi.ArgumentList.Add(fresh);
            psi.ArgumentList.Add(dir);
            psi.ArgumentList.Add(target);
            Process.Start(psi);
            return true;
        }
        return false;
    }
}
