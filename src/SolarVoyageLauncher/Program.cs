using Avalonia;
using Avalonia.Media;

namespace SolarVoyageLauncher;

internal static class Program
{
    public static string[] Args { get; private set; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        Args = args;
        SelfUpdater.CleanupAfterUpdate();
        // 확인용: --install-self (창 없이 런처만 제자리에 넣고 끝낸다)
        if (args.Contains("--install-self"))
        {
            Console.WriteLine(SelfInstaller.Install(repair: false) ?? "할 일 없음");
            return;
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new FontManagerOptions { DefaultFamilyName = "avares://SolarVoyageLauncher/Assets/Fonts#Pretendard" })
        .LogToTrace();
}
