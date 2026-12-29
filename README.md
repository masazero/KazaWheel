# KazaWheel

Windows 11 向けに「かざぐるマウス」の定番ホイール操作を再実装した軽量 C# (.NET 8) 常駐ユーティリティです。

## 実装機能

1. **スクロールホイールでカーソル直下ウィンドウをアクティブ化**
   * Win32 / Electron / WPF に加え、Windows 11 のストアアプリ（UWP `ApplicationFrameWindow` + `CoreWindow`、WinUI 3 `WinUIDesktopWin32WindowClass`）に対応。
   * Office / Excel で Alt キーヒントが誤爆しない安全な前面化処理（`SetForegroundWindow` → `AttachThreadInput` → `SwitchToThisWindow(..., false)`）を採用。
2. **ホイールでウィンドウ内の入力欄にもフォーカス**
   * 既にアクティブなウィンドウ内でも、カーソル直下の入力欄・テキストエリア・シート／リスト（Excel の検索欄・数式バー・シート、ブラウザの入力欄等）を UI Automation + Win32 `SetFocus` でフォーカス。
   * ボタンやリボン・メニューは対象外のため誤爆しません。
3. **タブ上でホイール回転によるタブ切り替え**
   * ブラウザ（Chrome / Edge / Brave / Firefox）・VS Code・Excel のシートタブは `Ctrl + PageDown / PageUp`、Windows 11 エクスプローラー・メモ帳・Windows Terminal・Win32 タブは `Ctrl + Tab / Ctrl + Shift + Tab` で自然に切り替え（下回転＝次のタブ、上回転＝前のタブ）。
   * タブバー位置はバックグラウンドの UI Automation でキャッシュし、Office リボンタブは誤爆防止のため除外しています。
4. **Shift + スクロールホイールで横スクロール**
   * ホイール下 = 右へスクロール、ホイール上 = 左へスクロール（標準向き）。
   * Excel（`XLMAIN` / `EXCEL7`）はネイティブの `Ctrl + Shift + 縦ホイール` へ自動切替、その他アプリは `Shift` を一時的に原子解放して `MOUSEEVENTF_HWHEEL` を送出。
5. **タスクバーのスピーカーアイコン上でホイール音量調整**
   * Windows 11 XAML タスクバーの音量／クイック設定ボタンを UI Automation でバックグラウンド検出し、Core Audio COM API で直接マスター音量を調整（出力デバイス切替に自動追従、ミュート中の音量アップで自動解除）。

## インストール（おすすめ）

GitHub Releases から **`KazaWheel-vX.Y.Z-Setup.exe`** をダウンロードして実行してください。

* `C:\Program Files\KazaWheel` にインストールされます（.NET 8 ランタイム同梱のため追加導入不要）。
* インストール時のチェックボックス（既定 ON）で **Windows 起動時の自動起動（管理者権限・UAC 確認なし）** がタスクスケジューラに自動登録されます。
* Windows の「アプリと機能」からアンインストールすると、常駐停止と自動起動タスクの削除まで自動で行います。

※ ポータブル版（ZIP）を手動で自動起動登録したい場合は、管理者 PowerShell で以下を実行してください：

```powershell
.\scripts\register-autostart.ps1 -ExePath "C:\Tools\KazaWheel\KazaWheel.exe"
```

## トレイメニュー操作

* **トレイアイコンを左クリック**: 一時停止 / 再開を切り替え（青＝動作中、灰＝一時停止中）
* **トレイアイコンを右クリック**:
  * 各機能の個別 ON / OFF
  * 音量ステップ幅の切り替え（`2%` / `4%` / `5%`）
  * 音量アイコン位置の再検出
  * 終了

## ビルド・テスト方法

```bash
# 単体テスト（Linux / Windows 両対応）
dotnet test

# Windows 11 向け軽量単一ファイル（.NET 8 デスクトップランタイム利用版）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/win-x64-fdd

# ランタイム同梱（.NET 未インストール PC でもそのまま動く完全単体版）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=true -o publish/win-x64
```
