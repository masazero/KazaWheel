using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using KazaWheel.App.Native;
using KazaWheel.Core;

namespace KazaWheel.App;

/// <summary>
/// System tray resident ApplicationContext providing version display, GitHub update check,
/// quick toggles, volume step selection, pause/resume, and manual taskbar volume-icon rescan.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private volatile KazaWheelSettings _settings = new();

    private readonly string _displayVersion;
    private readonly UpdateChecker _updateChecker = new();
    private readonly TaskbarVolumeLocator _volumeLocator;
    private readonly TabStripLocator _tabStripLocator;
    private readonly MouseHookService _hookService;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _activeIcon;
    private readonly Icon _pausedIcon;

    private readonly ToolStripMenuItem _versionItem;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _activateItem;
    private readonly ToolStripMenuItem _focusControlItem;
    private readonly ToolStripMenuItem _tabSwitchItem;
    private readonly ToolStripMenuItem _shiftHorizontalItem;
    private readonly ToolStripMenuItem _taskbarVolumeItem;
    private readonly ToolStripMenuItem _step2Item;
    private readonly ToolStripMenuItem _step4Item;
    private readonly ToolStripMenuItem _step5Item;
    private readonly ToolStripMenuItem _checkUpdateItem;
    private bool _checkingUpdate;

    public TrayApplicationContext()
    {
        _displayVersion = ResolveDisplayVersion();
        _volumeLocator = new TaskbarVolumeLocator();
        _tabStripLocator = new TabStripLocator();
        _hookService = new MouseHookService(
            new WindowActivator(),
            new HorizontalScrollInjector(),
            new TabSwitchInjector(),
            new CoreAudioVolumeController(),
            _volumeLocator,
            _tabStripLocator,
            () => _settings);

        _activeIcon = CreateTrayIcon(isPaused: false);
        _pausedIcon = CreateTrayIcon(isPaused: true);

        _versionItem = new ToolStripMenuItem($"KazaWheel {_displayVersion}") { Enabled = false };
        _statusItem = new ToolStripMenuItem("状態: 動作中") { Enabled = false };
        _pauseItem = new ToolStripMenuItem("一時停止", null, (_, _) => TogglePause()) { CheckOnClick = false };

        _activateItem = new ToolStripMenuItem("ホイールでカーソル直下をアクティブ化", null, (_, _) =>
        {
            _settings = _settings with { EnableActivateOnWheel = !_settings.EnableActivateOnWheel };
            SyncMenuChecks();
        });

        _focusControlItem = new ToolStripMenuItem("ホイールで入力欄にもフォーカス", null, (_, _) =>
        {
            _settings = _settings with { EnableFocusControlOnWheel = !_settings.EnableFocusControlOnWheel };
            SyncMenuChecks();
        });

        _tabSwitchItem = new ToolStripMenuItem("タブ上でホイールによるタブ切り替え", null, (_, _) =>
        {
            _settings = _settings with { EnableTabSwitchOnWheel = !_settings.EnableTabSwitchOnWheel };
            SyncMenuChecks();
        });

        _shiftHorizontalItem = new ToolStripMenuItem("Shift + ホイールで横スクロール", null, (_, _) =>
        {
            _settings = _settings with { EnableShiftHorizontalScroll = !_settings.EnableShiftHorizontalScroll };
            SyncMenuChecks();
        });

        _taskbarVolumeItem = new ToolStripMenuItem("スピーカーアイコン上で音量調整", null, (_, _) =>
        {
            _settings = _settings with { EnableTaskbarVolumeScroll = !_settings.EnableTaskbarVolumeScroll };
            SyncMenuChecks();
        });

        _step2Item = new ToolStripMenuItem("2%", null, (_, _) => SetVolumeStep(2.0f));
        _step4Item = new ToolStripMenuItem("4%（標準）", null, (_, _) => SetVolumeStep(4.0f));
        _step5Item = new ToolStripMenuItem("5%", null, (_, _) => SetVolumeStep(5.0f));

        var volumeStepMenu = new ToolStripMenuItem("音量ステップ幅");
        volumeStepMenu.DropDownItems.AddRange([_step2Item, _step4Item, _step5Item]);

        _notifyIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            Text = BuildTooltipText(isPaused: false),
            Visible = true,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                TogglePause();
            }
        };

        var rescanItem = new ToolStripMenuItem("音量アイコン位置を再検出", null, (_, _) =>
        {
            _volumeLocator.RequestRefreshAsync();
            _notifyIcon.ShowBalloonTip(1500, "KazaWheel", "タスクバーの音量アイコン位置を再検出しました。", ToolTipIcon.Info);
        });

        _checkUpdateItem = new ToolStripMenuItem("更新を確認...", null, async (_, _) => await CheckForUpdatesAsync());

        var exitItem = new ToolStripMenuItem("終了", null, (_, _) => ExitThread());

        var menu = new ContextMenuStrip();
        menu.Opening += (_, _) => UpdateStatusLabel();
        menu.Items.AddRange(
        [
            _versionItem,
            _statusItem,
            new ToolStripSeparator(),
            _activateItem,
            _focusControlItem,
            _tabSwitchItem,
            _shiftHorizontalItem,
            _taskbarVolumeItem,
            volumeStepMenu,
            new ToolStripSeparator(),
            rescanItem,
            _checkUpdateItem,
            _pauseItem,
            new ToolStripSeparator(),
            exitItem,
        ]);

        _notifyIcon.ContextMenuStrip = menu;

        SyncMenuChecks();
        _tabStripLocator.Start();
        _hookService.Start();
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_checkingUpdate)
        {
            return;
        }

        _checkingUpdate = true;
        _checkUpdateItem.Enabled = false;
        _checkUpdateItem.Text = "更新を確認中...";

        try
        {
            var result = await _updateChecker.CheckLatestAsync(_displayVersion);
            if (result.IsUpdateAvailable)
            {
                var answer = MessageBox.Show(
                    $"新しいバージョン {result.LatestVersion} が公開されています（現在: {result.CurrentVersion}）。\n\nGitHub のダウンロードページを開きますか？",
                    "KazaWheel - 更新があります",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (answer == DialogResult.Yes)
                {
                    OpenUrlInBrowser(result.ReleaseUrl);
                }
            }
            else
            {
                MessageBox.Show(
                    $"最新のバージョン（{result.CurrentVersion}）を使用しています。",
                    "KazaWheel - 更新の確認",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        catch
        {
            var answer = MessageBox.Show(
                "最新バージョンの確認に失敗しました（ネットワーク接続または GitHub API 制限を確認してください）。\n\nGitHub の Releases ページをブラウザで開きますか？",
                "KazaWheel - 更新の確認",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes)
            {
                OpenUrlInBrowser(AppVersionPolicy.DefaultReleasesUrl);
            }
        }
        finally
        {
            _checkUpdateItem.Text = "更新を確認...";
            _checkUpdateItem.Enabled = true;
            _checkingUpdate = false;
        }
    }

    private static void OpenUrlInBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell open failures.
        }
    }

    private static string ResolveDisplayVersion()
    {
        var assembly = typeof(TrayApplicationContext).Assembly;
        var infoAttr = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        return AppVersionPolicy.FormatDisplayVersion(infoAttr?.InformationalVersion, assembly.GetName().Version);
    }

    private string BuildTooltipText(bool isPaused)
    {
        var state = isPaused ? "一時停止中" : "動作中";
        var text = $"KazaWheel {_displayVersion}（{state}）";
        // NotifyIcon.Text is limited to 63 characters on Windows.
        return text.Length <= 63 ? text : text[..63];
    }

    private void TogglePause()
    {
        _settings = _settings with { IsPaused = !_settings.IsPaused };
        SyncMenuChecks();
    }

    private void SetVolumeStep(float stepPercent)
    {
        _settings = _settings with { VolumeStepPercent = stepPercent };
        SyncMenuChecks();
    }

    private void SyncMenuChecks()
    {
        var s = _settings;
        _pauseItem.Checked = s.IsPaused;
        _activateItem.Checked = s.EnableActivateOnWheel;
        _focusControlItem.Checked = s.EnableFocusControlOnWheel;
        _tabSwitchItem.Checked = s.EnableTabSwitchOnWheel;
        _shiftHorizontalItem.Checked = s.EnableShiftHorizontalScroll;
        _taskbarVolumeItem.Checked = s.EnableTaskbarVolumeScroll;

        _step2Item.Checked = Math.Abs(s.VolumeStepPercent - 2.0f) < 0.1f;
        _step4Item.Checked = Math.Abs(s.VolumeStepPercent - 4.0f) < 0.1f;
        _step5Item.Checked = Math.Abs(s.VolumeStepPercent - 5.0f) < 0.1f;

        _notifyIcon.Icon = s.IsPaused ? _pausedIcon : _activeIcon;
        _notifyIcon.Text = BuildTooltipText(s.IsPaused);
        UpdateStatusLabel();
    }

    private void UpdateStatusLabel()
    {
        var state = _settings.IsPaused ? "一時停止中" : "動作中";
        _statusItem.Text = $"状態: {state} / 音量アイコン: {_volumeLocator.GetStatusSummary()}";
    }

    private static Icon CreateTrayIcon(bool isPaused)
    {
        var resourceName = isPaused
            ? "KazaWheel.App.Assets.KazaWheelPaused.ico"
            : "KazaWheel.App.Assets.KazaWheel.ico";

        var assembly = typeof(TrayApplicationContext).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is not null)
        {
            return new Icon(stream, SystemInformation.SmallIconSize);
        }

        // Safe fallback if embedded resource is ever unavailable.
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var fill = isPaused ? Color.FromArgb(140, 140, 140) : Color.FromArgb(30, 144, 255);
            using var bgBrush = new SolidBrush(fill);
            g.FillEllipse(bgBrush, 2, 2, 28, 28);
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint hIcon);

    protected override void ExitThreadCore()
    {
        _notifyIcon.Visible = false;
        _hookService.Dispose();
        _tabStripLocator.Dispose();
        _volumeLocator.Dispose();
        _notifyIcon.Dispose();
        _activeIcon.Dispose();
        _pausedIcon.Dispose();
        base.ExitThreadCore();
    }
}
