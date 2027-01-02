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
   * ブラウザ（Chrome / Edge / Brave / Firefox）・VS Code・Excel のシートタブは `Ctrl + PageDown / PageUp`、Windows 11 エクスプローラー・メモ帳・Windows Terminal・Win32 タブは `Ctrl + Tab / Ctrl + Shift + Tab` で自然に切り替え（下回転＝次のタブ、上回転＝前のタブ、反転設定可）。
   * タブバー位置はバックグラウンドの UI Automation でキャッシュし、Office リボンタブは誤爆防止のため除外しています。
4. **Shift + スクロールホイールで横スクロール**
   * ホイール下 = 右へスクロール、ホイール上 = 左へスクロール（反転設定可）。
   * Excel（`XLMAIN` / `EXCEL7`）はネイティブの `Ctrl + Shift + 縦ホイール` へ自動切替、その他アプリは `Shift` を一時的に原子解放して `MOUSEEVENTF_HWHEEL` を送出。
5. **タスクバーのスピーカーアイコン上で音量調整 & 中クリックミュート**
   * Windows 11 XAML タスクバーの音量／クイック設定ボタンを UI Automation でバックグラウンド検出し、Core Audio COM API で直接マスター音量を調整（出力デバイス切替に自動追従、ミュート中の音量アップで自動解除）。
   * スピーカーアイコン上で **中クリック（ホイール押し込み）** するとワンクリックでミュートを ON / OFF できます。
6. **タイトルバーを Shift + 左クリックで最前面表示（Always-on-Top）切り替え**
   * ウィンドウのタイトルバー上で `Shift + 左クリック` すると、フォーカスを奪わずに最前面表示を ON / OFF できます（フリーズしたウィンドウでもブロックしない `SendMessageTimeout` 50ms ガード付き）。
7. **フォーカスを奪わないミニ半透明 OSD**
   * 音量調整・ミュート切り替え・最前面表示の切り替え時に、画面右下に小さな半透明 OSD を約 1.2 秒表示します（`WS_EX_NOACTIVATE | WS_EX_TRANSPARENT` によりクリック透過＆非フォーカス奪取）。
8. **設定の自動保存（JSON）& 設定画面 GUI & アプリ別除外リスト**
   * 変更した設定は `%APPDATA%\KazaWheel\settings.json` に自動保存され、次回起動時に復元されます。
   * トレイメニューの **「設定...」** から全機能の ON / OFF、方向反転、音量ステップ幅（`2%` / `4%` / `5%` / `10%`）、およびゲーム・リモートデスクトップ・CAD 等向けの **除外アプリリスト**（実行中アプリからの選択対応）を管理できます。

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
  * **設定...**（基本設定・除外アプリ管理画面を開く）
  * 各機能の個別 ON / OFF（自動保存）
  * 音量ステップ幅の切り替え（`2%` / `4%` / `5%` / `10%`）
  * 音量アイコン位置の再検出
  * 更新を確認...（GitHub Releases の最新バージョン確認）
  * 一時停止 / 終了

## ビルド・テスト方法

```bash
# 単体テスト（Linux / Windows 両対応）
dotnet test

# Windows 11 向け軽量単一ファイル（.NET 8 デスクトップランタイム利用版）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/win-x64-fdd

# ランタイム同梱（.NET 未インストール PC でもそのまま動く完全単体版）
dotnet publish src/KazaWheel.App/KazaWheel.App.csproj -c Release -r win-x64 -p:SelfContained=true -o publish/win-x64
```

---

## コード署名ポリシー・セキュリティ（Code Signing Policy）

- 配布バイナリはすべて本公開リポジトリのソースコードから GitHub Actions（[`.github/workflows/release.yml`](.github/workflows/release.yml)）で自動ビルドされています。
- ビルド透明性・署名範囲・プライバシー方針の詳細は **[Code Signing Policy (`CODE_SIGNING_POLICY.md`)](CODE_SIGNING_POLICY.md)** をご覧ください。
- **License**: [MIT License](LICENSE)

---

## English Overview

**KazaWheel** is a free, open-source (MIT) lightweight Windows 11 mouse wheel utility written in C# (.NET 8).

- **Key Features**: Activate/focus windows and inputs under the cursor on wheel scroll, scroll over tab bars to switch tabs (browsers, VS Code, Excel, Explorer, Terminal), `Shift + Wheel` horizontal scrolling, adjust system volume or middle-click mute over the Windows 11 taskbar speaker icon, `Shift + Left-Click` title bar to toggle Always-on-Top, unobtrusive translucent OSD, and per-app exclusion list.
- **Download**: Get the latest Windows 11 x64 installer (`Setup.exe`) or portable ZIP on [GitHub Releases](https://github.com/masazero/KazaWheel/releases).
- **Code Signing Policy & Privacy**: See [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md). KazaWheel collects zero telemetry and operates strictly locally.

