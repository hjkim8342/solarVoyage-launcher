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
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new FontManagerOptions { DefaultFamilyName = "avares://SolarVoyageLauncher/Assets/Fonts#Pretendard" })
        .LogToTrace();
}
