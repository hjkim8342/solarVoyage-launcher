using System.Text.Json;

namespace SolarVoyageLauncher;

/// <summary>
/// 설치 위치. 기본은 관리자 권한 없이 쓸 수 있는 사용자 폴더:
///   macOS   ~/Library/Application Support/SolarVoyage
///   Windows %LOCALAPPDATA%\SolarVoyage
/// 「설치 폴더 변경」으로 다른 곳을 고르면 그 위치를 기본 폴더의 launcher.json에 적어 둔다 (설정 파일은 옮기지 않는다).
/// 설치 폴더 안에 game/ (게임), downloads/ (받는 중인 파일), installed.json (설치된 버전).
/// </summary>
public static class Paths
{
    public const string FolderName = "SolarVoyage";

    public static string DefaultRoot { get; } = OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", FolderName);

    private static string SettingsFile => Path.Combine(DefaultRoot, "launcher.json");

    private sealed class Settings
    {
        public string? InstallRoot { get; set; }
        public bool ShortcutsMade { get; set; }
    }

    private static Settings _settings = new();

    public static string Root { get; private set; } = LoadRoot();

    public static bool IsDefault => SamePath(Root, DefaultRoot);

    public static string Game => Path.Combine(Root, "game");
    public static string GameNew => Path.Combine(Root, "game.new");
    public static string GameOld => Path.Combine(Root, "game.old");
    public static string Downloads => Path.Combine(Root, "downloads");
    public static string StateFile => Path.Combine(Root, "installed.json");

    private static string LoadRoot()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile), Manifest.Json);
                _settings = s ?? new Settings();
                if (!string.IsNullOrWhiteSpace(s?.InstallRoot))
                    return Path.GetFullPath(s.InstallRoot);
            }
        }
        catch
        {
            // 설정이 깨졌으면 기본 위치
        }
        return DefaultRoot;
    }

    /// <summary>설치 위치를 바꾸고 적어 둔다 (파일 옮기기는 GameInstall.MoveRootAsync).</summary>
    public static void SetRoot(string root)
    {
        Root = Path.GetFullPath(root);
        _settings.InstallRoot = IsDefault ? null : Root;
        SaveSettings();
    }

    /// <summary>Windows 바로가기를 이미 만들었는지.</summary>
    public static bool ShortcutsMade
    {
        get => _settings.ShortcutsMade;
        set
        {
            _settings.ShortcutsMade = value;
            SaveSettings();
        }
    }

    private static void SaveSettings()
    {
        Directory.CreateDirectory(DefaultRoot);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(_settings, Manifest.Json));
    }

    /// <summary>사용자가 고른 폴더 → 설치 폴더: 이름이 SolarVoyage면 그대로, 아니면 그 안에 SolarVoyage 폴더를 만든다.</summary>
    public static string RootForPicked(string picked)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked));
        return string.Equals(Path.GetFileName(full), FolderName, StringComparison.OrdinalIgnoreCase) ? full : Path.Combine(full, FolderName);
    }

    private static StringComparison Cmp => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string Norm(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));

    public static bool SamePath(string a, string b) => string.Equals(Norm(a), Norm(b), Cmp);

    /// <summary>child가 parent 안(같은 폴더 포함)인지.</summary>
    public static bool IsInside(string child, string parent)
        => (Norm(child) + Path.DirectorySeparatorChar).StartsWith(Norm(parent) + Path.DirectorySeparatorChar, Cmp);

    /// <summary>화면에 보일 경로: 홈 폴더는 ~ 로 줄인다.</summary>
    public static string Display(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return !OperatingSystem.IsWindows() && path.StartsWith(home) ? "~" + path[home.Length..] : path;
    }
}
