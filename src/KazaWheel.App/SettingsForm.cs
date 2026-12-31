using System.Drawing;
using System.Windows.Forms;
using KazaWheel.App.Native;
using KazaWheel.Core;

namespace KazaWheel.App;

/// <summary>
/// Clean Japanese WinForms settings dialog for configuring all KazaWheel features,
/// volume step/OSD options, direction inversions, and per-app process exclusions.
/// </summary>
internal sealed class SettingsForm : Form
{
    private static readonly (float Value, string Label)[] VolumeStepOptions =
    [
        (2.0f, "2%"),
        (4.0f, "4%（標準）"),
        (5.0f, "5%"),
        (10.0f, "10%"),
    ];

    private readonly ProcessNameCache _processNameCache;
    private readonly bool _preservePausedState;

    private readonly CheckBox _activateCheck;
    private readonly CheckBox _focusControlCheck;
    private readonly CheckBox _tabSwitchCheck;
    private readonly CheckBox _invertTabSwitchCheck;
    private readonly CheckBox _shiftHorizontalCheck;
    private readonly CheckBox _invertHorizontalCheck;

    private readonly CheckBox _taskbarVolumeCheck;
    private readonly CheckBox _taskbarMiddleMuteCheck;
    private readonly CheckBox _unmuteOnVolumeUpCheck;
    private readonly CheckBox _volumeOsdCheck;
    private readonly CheckBox _titleBarTopMostCheck;
    private readonly ComboBox _volumeStepCombo;

    private readonly ComboBox _runningAppsCombo;
    private readonly TextBox _manualProcessTextBox;
    private readonly ListBox _excludedListBox;

    public KazaWheelSettings ResultSettings { get; private set; }

    public SettingsForm(KazaWheelSettings currentSettings, ProcessNameCache processNameCache, Icon? windowIcon)
    {
        _processNameCache = processNameCache;
        _preservePausedState = currentSettings.IsPaused;
        ResultSettings = currentSettings;

        Text = "KazaWheel 設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Yu Gothic UI", 9.5f);
        ClientSize = new Size(520, 480);

        if (windowIcon is not null)
        {
            Icon = (Icon)windowIcon.Clone();
        }

        var tabs = new TabControl
        {
            Location = new Point(12, 12),
            Size = new Size(496, 412),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        };

        // --- Tab 1: General ---
        var generalTab = new TabPage("基本設定") { Padding = new Padding(10) };

        var wheelGroup = new GroupBox
        {
            Text = "ホイール・タブ操作",
            Location = new Point(10, 10),
            Size = new Size(468, 178),
        };

        _activateCheck = CreateCheckBox("ホイールでカーソル直下のウィンドウをアクティブ化", 14, 24);
        _focusControlCheck = CreateCheckBox("ホイールで入力欄にもフォーカスを合わせる", 14, 49);
        _tabSwitchCheck = CreateCheckBox("タブ上でホイールによるタブ切り替え", 14, 74);
        _invertTabSwitchCheck = CreateCheckBox("タブ切り替えの方向を反転する", 34, 98);
        _shiftHorizontalCheck = CreateCheckBox("Shift + ホイールで横スクロール", 14, 123);
        _invertHorizontalCheck = CreateCheckBox("横スクロールの方向を反転する", 34, 147);

        wheelGroup.Controls.AddRange(
        [
            _activateCheck,
            _focusControlCheck,
            _tabSwitchCheck,
            _invertTabSwitchCheck,
            _shiftHorizontalCheck,
            _invertHorizontalCheck,
        ]);

        var audioGroup = new GroupBox
        {
            Text = "音量・ウィンドウ操作",
            Location = new Point(10, 196),
            Size = new Size(468, 180),
        };

        _taskbarVolumeCheck = CreateCheckBox("スピーカーアイコン上でホイールによる音量調整", 14, 24);
        _taskbarMiddleMuteCheck = CreateCheckBox("スピーカーアイコン上で中クリックによるミュート切り替え", 14, 49);
        _unmuteOnVolumeUpCheck = CreateCheckBox("音量を上げた時に自動でミュートを解除する", 34, 73);
        _volumeOsdCheck = CreateCheckBox("音量・最前面切り替え時にミニ OSD を表示する", 14, 98);
        _titleBarTopMostCheck = CreateCheckBox("タイトルバーを Shift + 左クリックで最前面表示を切り替え", 14, 123);

        var stepLabel = new Label
        {
            Text = "音量ステップ幅:",
            AutoSize = true,
            Location = new Point(14, 151),
        };

        _volumeStepCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(122, 147),
            Size = new Size(125, 24),
        };
        foreach (var option in VolumeStepOptions)
        {
            _volumeStepCombo.Items.Add(option.Label);
        }

        audioGroup.Controls.AddRange(
        [
            _taskbarVolumeCheck,
            _taskbarMiddleMuteCheck,
            _unmuteOnVolumeUpCheck,
            _volumeOsdCheck,
            _titleBarTopMostCheck,
            stepLabel,
            _volumeStepCombo,
        ]);

        generalTab.Controls.AddRange([wheelGroup, audioGroup]);

        // --- Tab 2: Exclusions ---
        var exclusionTab = new TabPage("除外アプリ") { Padding = new Padding(10) };

        var descLabel = new Label
        {
            Text = "登録したアプリ上ではホイール操作や Shift + タイトルバー操作を無効にします。\nゲーム・リモートデスクトップ・CAD などの干渉防止に便利です。",
            Location = new Point(12, 10),
            Size = new Size(464, 38),
        };

        var runningLabel = new Label
        {
            Text = "実行中のアプリから選択:",
            AutoSize = true,
            Location = new Point(12, 54),
        };

        _runningAppsCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(12, 74),
            Size = new Size(292, 24),
        };

        var refreshRunningButton = new Button
        {
            Text = "再読込",
            Location = new Point(310, 73),
            Size = new Size(76, 26),
        };
        refreshRunningButton.Click += (_, _) => PopulateRunningApps();

        var addRunningButton = new Button
        {
            Text = "追加",
            Location = new Point(392, 73),
            Size = new Size(84, 26),
        };
        addRunningButton.Click += (_, _) =>
        {
            if (_runningAppsCombo.SelectedItem is string selected)
            {
                AddExcludedProcess(selected);
            }
        };

        var manualLabel = new Label
        {
            Text = "実行ファイル名を手入力 (例: mstsc.exe または valorant):",
            AutoSize = true,
            Location = new Point(12, 108),
        };

        _manualProcessTextBox = new TextBox
        {
            Location = new Point(12, 128),
            Size = new Size(374, 24),
            PlaceholderText = "例: mstsc.exe",
        };
        _manualProcessTextBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddExcludedProcess(_manualProcessTextBox.Text);
                _manualProcessTextBox.Clear();
            }
        };

        var addManualButton = new Button
        {
            Text = "追加",
            Location = new Point(392, 127),
            Size = new Size(84, 26),
        };
        addManualButton.Click += (_, _) =>
        {
            AddExcludedProcess(_manualProcessTextBox.Text);
            _manualProcessTextBox.Clear();
            _manualProcessTextBox.Focus();
        };

        var listLabel = new Label
        {
            Text = "除外リスト:",
            AutoSize = true,
            Location = new Point(12, 162),
        };

        _excludedListBox = new ListBox
        {
            Location = new Point(12, 182),
            Size = new Size(374, 162),
            SelectionMode = SelectionMode.MultiExtended,
        };

        var removeButton = new Button
        {
            Text = "選択を削除",
            Location = new Point(392, 182),
            Size = new Size(84, 28),
        };
        removeButton.Click += (_, _) => RemoveSelectedExcludedProcesses();

        var noteLabel = new Label
        {
            Text = "※ タスクバーのスピーカーアイコン上での音量調整・ミュートは常に有効です。",
            ForeColor = SystemColors.GrayText,
            AutoSize = true,
            Location = new Point(12, 352),
        };

        exclusionTab.Controls.AddRange(
        [
            descLabel,
            runningLabel,
            _runningAppsCombo,
            refreshRunningButton,
            addRunningButton,
            manualLabel,
            _manualProcessTextBox,
            addManualButton,
            listLabel,
            _excludedListBox,
            removeButton,
            noteLabel,
        ]);

        tabs.TabPages.AddRange([generalTab, exclusionTab]);

        // --- Bottom Buttons ---
        var resetButton = new Button
        {
            Text = "既定値に戻す",
            Location = new Point(12, 436),
            Size = new Size(110, 30),
        };
        resetButton.Click += (_, _) => ApplySettingsToControls(new KazaWheelSettings());

        var okButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(332, 436),
            Size = new Size(84, 30),
        };
        okButton.Click += (_, _) => ResultSettings = BuildSettingsFromControls();

        var cancelButton = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            Location = new Point(424, 436),
            Size = new Size(84, 30),
        };

        AcceptButton = okButton;
        CancelButton = cancelButton;

        Controls.AddRange([tabs, resetButton, okButton, cancelButton]);

        ApplySettingsToControls(currentSettings);
        PopulateRunningApps();
    }

    private static CheckBox CreateCheckBox(string text, int x, int y) =>
        new()
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
        };

    private void ApplySettingsToControls(KazaWheelSettings settings)
    {
        _activateCheck.Checked = settings.EnableActivateOnWheel;
        _focusControlCheck.Checked = settings.EnableFocusControlOnWheel;
        _tabSwitchCheck.Checked = settings.EnableTabSwitchOnWheel;
        _invertTabSwitchCheck.Checked = settings.InvertTabSwitch;
        _shiftHorizontalCheck.Checked = settings.EnableShiftHorizontalScroll;
        _invertHorizontalCheck.Checked = settings.InvertHorizontalScroll;

        _taskbarVolumeCheck.Checked = settings.EnableTaskbarVolumeScroll;
        _taskbarMiddleMuteCheck.Checked = settings.EnableTaskbarMiddleClickMute;
        _unmuteOnVolumeUpCheck.Checked = settings.UnmuteOnVolumeUp;
        _volumeOsdCheck.Checked = settings.EnableVolumeOsd;
        _titleBarTopMostCheck.Checked = settings.EnableTitleBarShiftClickTopMost;

        var selectedStepIndex = 1; // default 4%
        var bestDiff = float.MaxValue;
        for (var i = 0; i < VolumeStepOptions.Length; i++)
        {
            var diff = Math.Abs(VolumeStepOptions[i].Value - settings.VolumeStepPercent);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                selectedStepIndex = i;
            }
        }

        _volumeStepCombo.SelectedIndex = selectedStepIndex;

        _excludedListBox.Items.Clear();
        foreach (var proc in ExclusionPolicy.NormalizeList(settings.ExcludedProcesses))
        {
            _excludedListBox.Items.Add(proc);
        }
    }

    private KazaWheelSettings BuildSettingsFromControls()
    {
        var stepIndex = Math.Clamp(_volumeStepCombo.SelectedIndex, 0, VolumeStepOptions.Length - 1);
        var excluded = _excludedListBox.Items.Cast<string>().ToArray();

        return new KazaWheelSettings(
            EnableActivateOnWheel: _activateCheck.Checked,
            EnableFocusControlOnWheel: _focusControlCheck.Checked,
            EnableShiftHorizontalScroll: _shiftHorizontalCheck.Checked,
            EnableTaskbarVolumeScroll: _taskbarVolumeCheck.Checked,
            EnableTabSwitchOnWheel: _tabSwitchCheck.Checked,
            EnableTaskbarMiddleClickMute: _taskbarMiddleMuteCheck.Checked,
            EnableVolumeOsd: _volumeOsdCheck.Checked,
            EnableTitleBarShiftClickTopMost: _titleBarTopMostCheck.Checked,
            InvertHorizontalScroll: _invertHorizontalCheck.Checked,
            InvertTabSwitch: _invertTabSwitchCheck.Checked,
            VolumeStepPercent: VolumeStepOptions[stepIndex].Value,
            UnmuteOnVolumeUp: _unmuteOnVolumeUpCheck.Checked,
            IsPaused: _preservePausedState,
            ExcludedProcesses: ExclusionPolicy.NormalizeList(excluded));
    }

    private void PopulateRunningApps()
    {
        _runningAppsCombo.Items.Clear();
        foreach (var name in _processNameCache.GetRunningAppProcessNames())
        {
            _runningAppsCombo.Items.Add(name);
        }

        if (_runningAppsCombo.Items.Count > 0)
        {
            _runningAppsCombo.SelectedIndex = 0;
        }
    }

    private void AddExcludedProcess(string? rawName)
    {
        var normalized = ExclusionPolicy.NormalizeProcessName(rawName);
        if (normalized.Length == 0)
        {
            return;
        }

        var existing = _excludedListBox.Items.Cast<string>().ToList();
        if (existing.Contains(normalized, StringComparer.Ordinal))
        {
            return;
        }

        existing.Add(normalized);
        var sorted = ExclusionPolicy.NormalizeList(existing);
        _excludedListBox.Items.Clear();
        foreach (var item in sorted)
        {
            _excludedListBox.Items.Add(item);
        }
    }

    private void RemoveSelectedExcludedProcesses()
    {
        var selected = _excludedListBox.SelectedItems.Cast<object>().ToList();
        foreach (var item in selected)
        {
            _excludedListBox.Items.Remove(item);
        }
    }
}
