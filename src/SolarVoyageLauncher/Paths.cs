namespace SolarVoyageLauncher;

/// <summary>
/// 설치 위치 (관리자 권한 없이 쓸 수 있는 사용자 폴더):
///   macOS   ~/Library/Application Support/SolarVoyage
///   Windows %LOCALAPPDATA%\SolarVoyage
/// 안에 game/ (게임), downloads/ (받는 중인 파일), installed.json (설치된 버전).
/// </summary>
public static class Paths
{
    public static string Root { get; } = OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SolarVoyage")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "SolarVoyage");

    public static string Game => Path.Combine(Root, "game");
    public static string GameNew => Path.Combine(Root, "game.new");
    public static string GameOld => Path.Combine(Root, "game.old");
    public static string Downloads => Path.Combine(Root, "downloads");
    public static string StateFile => Path.Combine(Root, "installed.json");

    /// <summary>화면에 보일 경로: 홈 폴더는 ~ 로 줄인다.</summary>
    public static string Display(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return !OperatingSystem.IsWindows() && path.StartsWith(home) ? "~" + path[home.Length..] : path;
    }
}
