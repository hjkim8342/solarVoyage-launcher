using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SolarVoyageLauncher;

public partial class MainWindow : Window
{
    private enum Phase { Checking, Offline, NotInstalled, UpdateAvailable, Busy, Ready, Running }

    private Phase _phase = Phase.Checking;
    private Manifest? _manifest;
    private string? _installed;
    private CancellationTokenSource? _busy;
    private Process? _game;

    private static IBrush Res(string key) => (IBrush)Application.Current!.Resources[key]!;

    public MainWindow()
    {
        InitializeComponent();
        LauncherVersionText.Text = $"런처 v{SelfUpdater.CurrentVersion.ToString(3)}";
        PrimaryButton.Click += OnPrimary;
        OpenFolderButton.Click += (_, _) => Try(GameInstall.OpenFolder);
        ChangeFolderButton.Click += (_, _) => _ = ChangeFolderAsync();
        ReinstallButton.Click += (_, _) => _ = InstallAsync(reinstall: true);
        PlayOldButton.Click += (_, _) => Play();
        ReleasesButton.Click += (_, _) => Try(() => GameInstall.OpenUrl(Manifest.ReleasesPage));
        LauncherUpdateButton.Click += (_, _) => _ = UpdateLauncherAsync();
        // 제목 막대를 없앤 창: 빈 곳을 끌어 창을 옮긴다
        Root.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.Source is not Button && e.Source is not ScrollBar)
                BeginMoveDrag(e);
        };
        Opened += async (_, _) =>
        {
            GameInstall.CleanupPartial();
            await CheckAsync();
            // 확인용 옵션: --auto-install (설치/업데이트를 바로 진행), --auto-launcher-update (런처 업데이트를 바로 진행)
            if (Program.Args.Contains("--auto-install") && _phase is Phase.NotInstalled or Phase.UpdateAvailable)
                await InstallAsync(reinstall: false);
            if (Program.Args.Contains("--auto-launcher-update") && LauncherUpdateButton.IsVisible)
                await UpdateLauncherAsync();
            // 확인용: --move-to <폴더> (설치 폴더 변경을 고르는 창 없이 바로)
            var mv = Array.IndexOf(Program.Args, "--move-to");
            if (mv >= 0 && mv + 1 < Program.Args.Length)
                await ChangeFolderAsync(Program.Args[mv + 1]);
            await SnapshotIfAsked();
        };
        Closing += (_, e) =>
        {
            if (_phase == Phase.Busy)
                _busy?.Cancel();
        };
    }

    // ── 상태 ────────────────────────────────────────────

    private async Task CheckAsync()
    {
        _installed = GameInstall.InstalledVersion();
        SetPhase(Phase.Checking);
        try
        {
            _manifest = await Manifest.FetchAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            _manifest = null;
        }
        ShowNotes();
        ShowLauncherUpdate();
        Refresh();
    }

    private void Refresh()
    {
        _installed = GameInstall.InstalledVersion();
        if (_game is { HasExited: false })
            SetPhase(Phase.Running);
        else if (_manifest == null)
            SetPhase(Phase.Offline);
        else if (_installed == null)
            SetPhase(Phase.NotInstalled);
        else if (Versions.IsNewer(_manifest.Game.Version, _installed))
            SetPhase(Phase.UpdateAvailable);
        else
            SetPhase(Phase.Ready);
    }

    private void SetPhase(Phase p, string? title = null, string? detail = null)
    {
        _phase = p;
        var latest = _manifest?.Game;
        var size = latest?.ForThisPlatform?.Size ?? 0;
        PrimaryButton.Classes.Set("cancel", p == Phase.Busy);
        Progress.IsVisible = p == Phase.Busy;
        PlayOldButton.IsVisible = p == Phase.UpdateAvailable;
        ReinstallButton.IsEnabled = _manifest != null && _installed != null && p is Phase.Ready or Phase.UpdateAvailable or Phase.Offline;
        ReinstallButton.IsVisible = _installed != null;
        ChangeFolderButton.IsEnabled = p is not (Phase.Busy or Phase.Running or Phase.Checking);
        StatusDot.Fill = p switch
        {
            Phase.Ready or Phase.Running => Res("Good"),
            Phase.UpdateAvailable or Phase.NotInstalled or Phase.Busy => Res("Accent"),
            Phase.Offline => Res("Warm"),
            _ => Res("Dim"),
        };
        (PrimaryButton.Content, PrimaryButton.IsEnabled, StatusTitle.Text, StatusDetail.Text) = p switch
        {
            Phase.Checking => ("확인 중", false, "업데이트 확인 중", "최신 버전을 확인하고 있습니다"),
            Phase.Offline when _installed != null => ("게임 시작", true, "업데이트를 확인하지 못했습니다",
                $"설치된 v{_installed}로 시작할 수 있습니다 · 인터넷 연결을 확인해 주세요"),
            Phase.Offline => ("다시 시도", true, "서버에 연결하지 못했습니다", "인터넷 연결을 확인한 뒤 다시 시도해 주세요"),
            Phase.NotInstalled => ("설치", true, $"태양계 둘러보기 v{latest!.Version}", $"받을 크기 {Format.Bytes(size)} · 설치 위치 {Paths.Display(Paths.Root)}"),
            Phase.UpdateAvailable => ("업데이트", true, $"새 버전 v{latest!.Version}",
                $"설치된 버전 v{_installed} · 받을 크기 {Format.Bytes(size)}"),
            Phase.Ready => ("게임 시작", true, $"최신 버전입니다 · v{_installed}", $"준비되었습니다 · 설치 위치 {Paths.Display(Paths.Root)}"),
            Phase.Running => ("실행 중", false, $"게임 실행 중 · v{_installed}", "게임을 끄면 런처가 다시 열립니다"),
            _ => ("취소", true, title ?? "", detail ?? ""),
        };
        if (p == Phase.Busy)
        {
            StatusTitle.Text = title ?? StatusTitle.Text;
            StatusDetail.Text = detail ?? StatusDetail.Text;
        }
    }

    private async void OnPrimary(object? sender, RoutedEventArgs e)
    {
        switch (_phase)
        {
            case Phase.Busy:
                _busy?.Cancel();
                break;
            case Phase.Offline when _installed == null:
                await CheckAsync();
                break;
            case Phase.NotInstalled:
            case Phase.UpdateAvailable:
                await InstallAsync(reinstall: false);
                break;
            case Phase.Ready:
            case Phase.Offline:
                Play();
                break;
        }
    }

    // ── 설치 · 업데이트 ──────────────────────────────────

    private async Task InstallAsync(bool reinstall)
    {
        if (_manifest == null || _phase == Phase.Busy)
            return;
        var game = _manifest.Game;
        var verb = reinstall ? "다시 설치" : _installed == null ? "설치" : "업데이트";
        _busy = new CancellationTokenSource();
        Progress.IsIndeterminate = false;
        Progress.Value = 0;
        SetPhase(Phase.Busy, $"v{game.Version} {verb} — 받는 중", "연결하는 중…");
        var progress = new Progress<DownloadProgress>(d =>
        {
            Progress.Value = d.Total > 0 ? (double)d.Done / d.Total : 0;
            var eta = d.BytesPerSecond > 0 ? $" · {Format.Duration((d.Total - d.Done) / d.BytesPerSecond)} 남음" : "";
            var speed = d.BytesPerSecond > 0 ? $" · {Format.Bytes(d.BytesPerSecond)}/s" : "";
            StatusDetail.Text = $"{Format.Bytes(d.Done)} / {Format.Bytes(d.Total)}{speed}{eta}";
        });
        try
        {
            await GameInstall.InstallAsync(game, progress, phase =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    StatusTitle.Text = $"v{game.Version} {verb} — {phase}";
                    if (phase == "설치하는 중")
                    {
                        Progress.IsIndeterminate = true;
                        StatusDetail.Text = "압축을 풀고 있습니다";
                    }
                });
            }, _busy.Token);
            Refresh();
            ShowNotes(); // "설치됨" 표시 갱신
            StatusTitle.Text = $"v{game.Version} {verb} 완료";
            // 게임은 이미 설치됐으니 런처를 옮기지 못해도 설치 실패로 치지 않는다
            try
            {
                if (await Task.Run(() => SelfInstaller.Install(repair: reinstall)) is { } done)
                    StatusDetail.Text = done;
            }
            catch (Exception ex)
            {
                StatusDetail.Text = $"런처를 앱 목록에 넣지 못했습니다 · {ex.Message}";
            }
        }
        catch (OperationCanceledException)
        {
            GameInstall.CleanupPartial();
            Refresh();
            StatusDetail.Text = $"{verb}를 취소했습니다";
        }
        catch (Exception ex)
        {
            GameInstall.CleanupPartial();
            Refresh();
            StatusTitle.Text = $"{verb}하지 못했습니다";
            StatusDetail.Text = ex.Message;
            StatusDot.Fill = Res("Warm");
        }
        finally
        {
            Progress.IsIndeterminate = false;
            _busy = null;
        }
    }

    // ── 설치 폴더 변경 ──────────────────────────────────

    private async Task ChangeFolderAsync(string? picked = null)
    {
        if (_phase is Phase.Busy or Phase.Running or Phase.Checking)
            return;
        if (picked == null)
        {
            var start = await StorageProvider.TryGetFolderFromPathAsync(new Uri(Directory.Exists(Paths.Root) ? Paths.Root : Paths.DefaultRoot));
            var folders = await StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
            {
                Title = "게임을 설치할 폴더 고르기 (그 안에 SolarVoyage 폴더를 만듭니다)",
                AllowMultiple = false,
                SuggestedStartLocation = start,
            });
            picked = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
            if (picked == null)
                return;
        }
        var root = Paths.RootForPicked(picked);
        if (Paths.SamePath(root, Paths.Root))
        {
            StatusDetail.Text = $"이미 이 폴더에 설치되어 있습니다 · {Paths.Display(root)}";
            return;
        }
        _busy = new CancellationTokenSource();
        Progress.IsIndeterminate = true;
        SetPhase(Phase.Busy, "설치 폴더 변경", $"{Paths.Display(Paths.Root)} → {Paths.Display(root)}");
        PrimaryButton.IsEnabled = false; // 옮기는 중에는 멈추지 않는다 (반쯤 옮긴 채로 남지 않게)
        try
        {
            await GameInstall.MoveRootAsync(root, phase => Dispatcher.UIThread.Invoke(() => StatusTitle.Text = $"설치 폴더 변경 — {phase}"), CancellationToken.None);
            Refresh();
            ShowNotes();
            StatusTitle.Text = "설치 폴더를 바꿨습니다";
            StatusDetail.Text = $"설치 위치 {Paths.Display(Paths.Root)}";
        }
        catch (Exception ex)
        {
            Refresh();
            StatusTitle.Text = "설치 폴더를 바꾸지 못했습니다";
            StatusDetail.Text = ex.Message;
            StatusDot.Fill = Res("Warm");
        }
        finally
        {
            Progress.IsIndeterminate = false;
            _busy = null;
        }
    }

    private void Play()
    {
        try
        {
            _game = GameInstall.Launch();
            _game.EnableRaisingEvents = true;
            _game.Exited += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                _game = null;
                WindowState = WindowState.Normal;
                Activate();
                Refresh();
            });
            SetPhase(Phase.Running);
            WindowState = WindowState.Minimized;
        }
        catch (Exception ex)
        {
            StatusTitle.Text = "게임을 실행하지 못했습니다";
            StatusDetail.Text = ex.Message;
            StatusDot.Fill = Res("Warm");
        }
    }

    // ── 런처 업데이트 ───────────────────────────────────

    private void ShowLauncherUpdate()
    {
        var l = _manifest?.Launcher;
        var newer = l != null && l.ForThisPlatform != null && Versions.IsNewer(l.Version, SelfUpdater.CurrentVersion.ToString(3));
        LauncherUpdateButton.IsVisible = newer;
        if (newer)
            LauncherUpdateButton.Content = $"런처 업데이트 v{l!.Version}";
    }

    private async Task UpdateLauncherAsync()
    {
        if (_manifest == null || _phase == Phase.Busy)
            return;
        if (!SelfUpdater.CanUpdateInPlace())
        {
            // 쓸 수 없는 곳(읽기 전용 위치 등)에 있으면 새 런처를 직접 받게 한다
            Try(() => GameInstall.OpenUrl(Manifest.ReleasesPage));
            return;
        }
        LauncherUpdateButton.IsEnabled = false;
        LauncherUpdateButton.Content = "런처 받는 중…";
        try
        {
            var progress = new Progress<DownloadProgress>(d =>
                LauncherUpdateButton.Content = d.Total > 0 ? $"런처 받는 중 {100.0 * d.Done / d.Total:0}%" : "런처 받는 중…");
            if (await SelfUpdater.UpdateAsync(_manifest.Launcher, progress, CancellationToken.None))
                Close();
        }
        catch (Exception ex)
        {
            LauncherUpdateButton.IsEnabled = true;
            LauncherUpdateButton.Content = "런처 업데이트 다시 시도";
            StatusTitle.Text = "런처를 업데이트하지 못했습니다";
            StatusDetail.Text = ex.Message;
        }
    }

    // ── 업데이트 소식 ───────────────────────────────────

    private void ShowNotes()
    {
        NotesPanel.Children.Clear();
        var history = _manifest?.History ?? new List<ReleaseNote>();
        if (history.Count == 0)
        {
            NotesPanel.Children.Add(new TextBlock
            {
                Text = _manifest == null ? "인터넷에 연결되면 업데이트 소식을 보여 드립니다." : "아직 소식이 없습니다.",
                Classes = { "dim" }, FontSize = 13, TextWrapping = TextWrapping.Wrap,
            });
            return;
        }
        foreach (var r in history.Take(20))
        {
            var block = new StackPanel { Spacing = 6 };
            var head = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 10 };
            var isInstalled = _installed != null && Versions.Parse(r.Version) == Versions.Parse(_installed);
            head.Children.Add(new TextBlock { Text = $"v{r.Version}", FontSize = 15, FontWeight = FontWeight.SemiBold,
                Foreground = r == history[0] ? Res("Accent") : Res("Ink") });
            head.Children.Add(new TextBlock { Text = r.Date, FontSize = 12, Classes = { "dim" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom });
            if (isInstalled)
                head.Children.Add(new TextBlock { Text = "설치됨", FontSize = 11, Foreground = Res("Good"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom });
            block.Children.Add(head);
            foreach (var n in r.Notes)
            {
                var row = new DockPanel();
                var bullet = new Ellipse { Width = 4, Height = 4, Fill = Res("Dim"), Margin = new Thickness(2, 7, 10, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
                DockPanel.SetDock(bullet, Dock.Left);
                row.Children.Add(bullet);
                row.Children.Add(new TextBlock { Text = n, FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 19, Foreground = new SolidColorBrush(Color.Parse("#D2DCEA")) });
                block.Children.Add(row);
            }
            NotesPanel.Children.Add(block);
        }
    }

    private void Try(Action a)
    {
        try { a(); }
        catch (Exception ex)
        {
            StatusDetail.Text = ex.Message;
        }
    }

    // ── 확인용: --snapshot <png> 이면 창을 그림으로 저장하고 끈다 ──

    private async Task SnapshotIfAsked()
    {
        var i = Array.IndexOf(Program.Args, "--snapshot");
        if (i < 0 || i + 1 >= Program.Args.Length)
            return;
        await Task.Delay(1200);
        var scale = RenderScaling;
        var size = new PixelSize((int)(Bounds.Width * scale), (int)(Bounds.Height * scale));
        using var bmp = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bmp.Render(this);
        bmp.Save(Program.Args[i + 1]);
        Close();
    }
}
