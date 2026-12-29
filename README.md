# KazaWheel

Windows 11 向けに「かざぐるマウス」の必須ホイール操作 3 機能だけを再実装した軽量 C# (.NET 8) 常駐ユーティリティです。

## 実装機能

1. **スクロールホイールでカーソル直下ウィンドウをアクティブ化**
   * Win32 / Electron / WPF に加え、Windows 11 のストアアプリ（UWP `ApplicationFrameWindow` + `CoreWindow`、WinUI 3 `WinUIDesktopWin32WindowClass`）に対応。
   * `SetForegroundWindow` → `AttachThreadInput`（UWP 子 `CoreWindow` スレッド含む）→ `SwitchToThisWindow` の 3 段階フォールバックで確実に前面化します。
   * タスクバー・デスクトップ・スタートメニュー／クイック設定フライアウト・DWM クローク済みウィンドウ・`WS_EX_NOACTIVATE` は誤爆防止のため除外しています。
2. **Shift + スクロールホイールで横スクロール**
   * ホイール下 = 右へスクロール、ホイール上 = 左へスクロール（Windows / Chrome 標準向き）。
   * 元の縦ホイールを抑制し、`SendInput` (`MOUSEEVENTF_HWHEEL`) を再入防止タグ付きで送出するため二重スクロールになりません。
3. **タスクバーのスピーカーアイコン上でホイール音量調整**
   * Windows 11 XAML タスクバーの音量／クイック設定ボタン（`SystemTray.OmniButtonRight` 等）をバックグラウンドスレッドの UI Automation で検出し、矩形をキャッシュしてフック内は O(1) で判定します。
   * 隣接する時計やネットワークボタンへはみ出さないよう余白をクランプしつつ、高 DPI 環境でも狙いやすいヒット領域を自動計算します。
   * Windows Core Audio COM API を直接叩くため、イヤホン／スピーカー切替にも自動追従し、ミュート中の音量アップ時は自動でミュート解除します。

## 管理者権限と自動起動

* `app.manifest` に `requireAdministrator` と `PerMonitorV2` DPI 対応を設定済みです。タスクマネージャーや管理者権限ターミナル等でも UIPI に阻まれず動作します。
* 起動のたびに UAC 確認を出したくない場合は、付属の PowerShell スクリプトでタスクスケジューラに登録してください（管理者 PowerShell で実行）：

```powershell
# 登録
.\scripts\register-autostart.ps1 -ExePath "C:\Tools\KazaWheel\KazaWheel.exe"

# 解除
.\scripts\register-autostart.ps1 -Unregister
```

## トレイメニュー操作

* **トレイアイコンを左クリック**: 一時停止 / 再開を切り替え（青＝動作中、灰＝一時停止中）
* **トレイアイコンを右クリック**:
  * 各機能の個別 ON / OFF
  * 音量ステップ幅の切り替え（`2%` / `4%` / `5%`）
  * 音量アイコン位置の再検出（マルチモニタ変更後や Explorer 再起動後用）
  * 終了

## ビルド・テスト方法

```bash
# 単体テスト（Linux / Windows 両対応）
dotnet test

# Windows 11 向け軽量単一ファイル（.NET 8 デスクトップランタイム利用版・約 205KB）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/win-x64-fdd

# ランタイム同梱（.NET 未インストール PC でもそのまま動く完全単体版）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=true -o publish/win-x64
```
