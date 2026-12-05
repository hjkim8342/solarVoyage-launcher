using System.Diagnostics;
using System.Security.Cryptography;

namespace SolarVoyageLauncher;

public readonly record struct DownloadProgress(long Done, long Total, double BytesPerSecond);

public static class Downloader
{
    /// <summary>파일을 받으며 SHA-256을 같이 계산해 manifest 값과 맞춘다. 다르면 지우고 예외.</summary>
    public static async Task DownloadAsync(Package pkg, string file, IProgress<DownloadProgress> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var http = Manifest.NewClient(Timeout.InfiniteTimeSpan);
        using var resp = await http.GetAsync(pkg.Url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? pkg.Size;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        long done = 0;
        var clock = Stopwatch.StartNew();
        var lastReport = TimeSpan.Zero;
        // 속도는 최근 몇 초 기준 (처음 연결 지연에 끌려가지 않게)
        var window = new Queue<(TimeSpan t, long done)>();
        try
        {
            await using (var src = await resp.Content.ReadAsStreamAsync(ct))
            await using (var dst = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
            {
                int n;
                while ((n = await src.ReadAsync(buffer, ct)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                    hash.AppendData(buffer, 0, n);
                    done += n;
                    var now = clock.Elapsed;
                    if (now - lastReport > TimeSpan.FromMilliseconds(150))
                    {
                        lastReport = now;
                        window.Enqueue((now, done));
                        while (window.Count > 2 && now - window.Peek().t > TimeSpan.FromSeconds(4))
                            window.Dequeue();
                        var (t0, d0) = window.Peek();
                        var dt = (now - t0).TotalSeconds;
                        progress.Report(new DownloadProgress(done, total, dt > 0.3 ? (done - d0) / dt : 0));
                    }
                }
            }
            progress.Report(new DownloadProgress(done, total, 0));
            var actual = Convert.ToHexString(hash.GetHashAndReset());
            if (pkg.Sha256.Length > 0 && !actual.Equals(pkg.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("받은 파일이 손상되었습니다 (체크섬 불일치). 다시 시도해 주세요.");
        }
        catch
        {
            TryDelete(file);
            throw;
        }
    }

    /// <summary>zip 풀기. macOS는 ditto (실행 권한 · 앱 번들 속성을 그대로 살린다), Windows는 .NET ZipFile.</summary>
    public static async Task ExtractAsync(string zip, string dest, CancellationToken ct)
    {
        if (Directory.Exists(dest))
            Directory.Delete(dest, true);
        Directory.CreateDirectory(dest);
        if (OperatingSystem.IsMacOS())
        {
            var psi = new ProcessStartInfo("/usr/bin/ditto") { UseShellExecute = false, RedirectStandardError = true };
            psi.ArgumentList.Add("-x");
            psi.ArgumentList.Add("-k");
            psi.ArgumentList.Add(zip);
            psi.ArgumentList.Add(dest);
            using var p = Process.Start(psi)!;
            var err = await p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            if (p.ExitCode != 0)
                throw new IOException($"압축을 풀지 못했습니다: {err.Trim()}");
            // 런처가 직접 받은 파일에는 격리 속성이 없지만, 혹시 붙어 있으면 지운다 (게임이 '손상됨'으로 막히지 않게).
            Run("/usr/bin/xattr", "-dr", "com.apple.quarantine", dest);
        }
        else
            await Task.Run(() => System.IO.Compression.ZipFile.ExtractToDirectory(zip, dest, overwriteFiles: true), ct);
    }

    public static void Run(string exe, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in args)
                psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            p?.WaitForExit(30_000);
        }
        catch
        {
            // 보조 작업이라 실패해도 넘어간다
        }
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
            else if (Directory.Exists(path)) Directory.Delete(path, true);
        }
        catch
        {
            // 다음에 다시 지운다
        }
    }

    public static bool EnoughSpace(string folder, long needed)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var root = Path.GetPathRoot(Path.GetFullPath(folder));
            return root == null || new DriveInfo(root).AvailableFreeSpace > needed;
        }
        catch
        {
            return true; // 모르면 막지 않는다
        }
    }
}
