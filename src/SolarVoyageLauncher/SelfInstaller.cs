using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;

namespace SolarVoyageLauncher;

/// <summary>
/// 게임을 설치할 때 런처 자신도 제자리에 넣는다 (압축을 푼 다운로드 폴더에만 남지 않게).
///   Windows: %LOCALAPPDATA%\SolarVoyage에 복사하고 시작 메뉴 · 바탕 화면에 바로가기를 만든다.
///   macOS:   응용 프로그램 폴더로 옮긴다 (쓸 수 없으면 ~/Applications). 실행 중인 원래 앱은 런처가 꺼진 뒤 지운다.
/// 이미 제자리에 있거나 더 새 런처가 있으면 덮어쓰지 않는다.
/// </summary>
public static class SelfInstaller
{
    public const string AppName = "태양계 둘러보기";
    private const string BundleId = "com.hjkim.solarvoyage.launcher";

    /// <summary>이번 실행에서 제자리에 넣은 런처. 이어서 런처를 업데이트하면 이쪽을 바꾼다.</summary>
    public static string? Installed { get; private set; }

    /// <param name="repair">다시 설치: 지운 바로가기도 다시 만든다.</param>
    /// <returns>화면에 보일 안내. 한 일이 없으면 null.</returns>
    public static string? Install(bool repair)
    {
        if (OperatingSystem.IsWindows())
            return InstallWindows(repair);
        return OperatingSystem.IsMacOS() ? InstallMac() : null;
    }

    // ── Windows ─────────────────────────────────────────

    [SupportedOSPlatform("windows")]
    private static string? InstallWindows(bool repair)
    {
        var exe = Environment.ProcessPath!;
        Directory.CreateDirectory(Paths.DefaultRoot);
        var target = Path.Combine(Paths.DefaultRoot, "SolarVoyageLauncher.exe");
        if (!Paths.SamePath(exe, target))
        {
            if (!File.Exists(target) || IsOlder(FileVersionInfo.GetVersionInfo(target).FileVersion))
            {
                File.Copy(exe, target + ".new", overwrite: true);
                if (File.Exists(target))
                    File.Move(target, target + ".old", overwrite: true); // 켜져 있어도 이름은 바꿀 수 있다
                File.Move(target + ".new", target);
            }
            Installed = target;
        }
        // 바로가기는 처음 한 번만 (사용자가 지운 것을 업데이트 때마다 되살리지 않게)
        if (Paths.ShortcutsMade && !repair)
            return null;
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
        {
            var dir = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.Create);
            CreateShortcut(Path.Combine(dir, AppName + ".lnk"), target);
        }
        Paths.ShortcutsMade = true;
        return "시작 메뉴와 바탕 화면에 바로가기를 만들었습니다";
    }

    [SupportedOSPlatform("windows")]
    private static void CreateShortcut(string lnk, string target)
    {
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(target);
        link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
        link.SetIconLocation(target, 0);
        link.SetDescription(AppName);
        ((IPersistFile)link).Save(lnk, true);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    // 메서드 순서가 곧 COM 표의 순서라 쓰지 않는 것도 적어야 한다
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, uint flags);
        void GetIDList(out IntPtr idl);
        void SetIDList(IntPtr idl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    // ── macOS ───────────────────────────────────────────

    [SupportedOSPlatform("macos")]
    private static string? InstallMac()
    {
        var bundle = SelfUpdater.MacBundle();
        if (bundle == null || Installed != null)
            return null;
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications");
        // 확인용: SVL_APPS_DIR이면 진짜 응용 프로그램 폴더 대신 그곳에 넣는다
        var test = Environment.GetEnvironmentVariable("SVL_APPS_DIR");
        string[] folders = string.IsNullOrEmpty(test) ? ["/Applications", home] : [test];
        if (folders.Any(f => Paths.IsInside(bundle, f)))
            return null;

        Exception? error = null;
        foreach (var folder in folders)
        {
            var target = Path.Combine(folder, AppName + ".app");
            var fresh = Path.Combine(folder, $".svl-install-{Environment.ProcessId}.app");
            try
            {
                Directory.CreateDirectory(folder);
                if (Directory.Exists(target))
                {
                    if (GameInstall.PlistValue(target, "CFBundleIdentifier") != BundleId)
                        throw new IOException($"{Paths.Display(target)}에 다른 앱이 있습니다.");
                    if (!IsOlder(GameInstall.PlistValue(target, "CFBundleShortVersionString")))
                    {
                        Installed = target;
                        return null;
                    }
                }
                using (var p = Process.Start(new ProcessStartInfo("/usr/bin/ditto", [bundle, fresh]) { UseShellExecute = false, RedirectStandardError = true })!)
                {
                    var err = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0)
                        throw new IOException(err.Trim());
                }
                Downloader.Run("/usr/bin/xattr", "-dr", "com.apple.quarantine", fresh);
                if (Directory.Exists(target))
                    Directory.Delete(target, true);
                Directory.Move(fresh, target);
                Installed = target;
                RemoveAfterExit(OriginalBundle(bundle), target);
                return "런처를 응용 프로그램 폴더로 옮겼습니다";
            }
            catch (Exception e)
            {
                error = e;
                Downloader.TryDelete(fresh);
            }
        }
        throw error!;
    }

    /// <summary>실행 중인 앱은 바로 지우면 아직 안 읽은 파일이 사라지므로, 런처가 꺼진 뒤에 지운다.</summary>
    private static void RemoveAfterExit(string? old, string target)
    {
        if (old == null || Paths.SamePath(old, target) || GameInstall.PlistValue(old, "CFBundleIdentifier") != BundleId)
            return;
        const string script = """
            while kill -0 "$1" 2>/dev/null; do sleep 0.5; done
            [ -d "$3" ] && rm -rf "$2"
            # 앱 목록이 지운 쪽을 계속 가리키지 않게 다시 등록한다
            "$4" -u "$2" >/dev/null 2>&1
            "$4" -f "$3" >/dev/null 2>&1
            """;
        const string register = "/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister";
        Process.Start(new ProcessStartInfo("/bin/sh", ["-c", script, "svl-install", Environment.ProcessId.ToString(), old, target, register]) { UseShellExecute = false });
    }

    /// <summary>
    /// macOS는 다운로드 폴더에서 바로 연 앱을 임시 읽기 전용 위치(AppTranslocation)에서 실행한다.
    /// 그때의 진짜 위치를 찾는다. 못 찾으면 null (원래 파일을 그대로 둔다).
    /// </summary>
    [SupportedOSPlatform("macos")]
    private static string? OriginalBundle(string bundle)
    {
        if (!bundle.Contains("/AppTranslocation/"))
            return bundle;
        try
        {
            var path = Encoding.UTF8.GetBytes(bundle);
            var url = CFURLCreateFromFileSystemRepresentation(IntPtr.Zero, path, path.Length, true);
            if (url == IntPtr.Zero)
                return null;
            var original = SecTranslocateCreateOriginalPathForURL(url, IntPtr.Zero);
            CFRelease(url);
            if (original == IntPtr.Zero)
                return null;
            var buffer = new byte[4096];
            var ok = CFURLGetFileSystemRepresentation(original, true, buffer, buffer.Length);
            CFRelease(original);
            var result = ok ? Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0)) : null;
            return result != null && !result.Contains("/AppTranslocation/") && result.TrimEnd('/').EndsWith(".app") ? result : null;
        }
        catch
        {
            return null;
        }
    }

    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [DllImport(CF)]
    private static extern IntPtr CFURLCreateFromFileSystemRepresentation(IntPtr allocator, byte[] path, nint length, [MarshalAs(UnmanagedType.U1)] bool isDirectory);

    [DllImport(CF)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool CFURLGetFileSystemRepresentation(IntPtr url, [MarshalAs(UnmanagedType.U1)] bool resolve, [Out] byte[] buffer, nint size);

    [DllImport(CF)]
    private static extern void CFRelease(IntPtr obj);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern IntPtr SecTranslocateCreateOriginalPathForURL(IntPtr url, IntPtr error);

    private static bool IsOlder(string? version)
        => string.IsNullOrWhiteSpace(version) || Versions.IsNewer(SelfUpdater.CurrentVersion.ToString(3), version);
}
