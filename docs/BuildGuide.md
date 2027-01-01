# ビルド方法（開発者向け）

このドキュメントは、かんたんルーレット（AppRoulette）をビルドして、
Microsoft Store に提出するパッケージ（MSIX）を作る方法をまとめたものです。

## データとログの保存先

| | 場所 |
| --- | --- |
| データ | `%LOCALAPPDATA%\Packages\<パッケージ名>\LocalCache\Local\AppRoulette` |
| エラーのログ | `%LOCALAPPDATA%\Packages\<パッケージ名>\LocalState\logs\error.log` |

データは、コード上は `%LOCALAPPDATA%\AppRoulette` に保存します。
アプリが新しく作るファイルとフォルダーを、MSIX がパッケージ専用のフォルダーに
リダイレクトするため、上の場所に置かれます。

- 以前の exe 版（パッケージなしの版）を使ったことがある PC では、
  `%LOCALAPPDATA%\AppRoulette` が既にあります。MSIX は既にあるファイルへの書き込みを
  リダイレクトしないため、その PC ではストア版も `%LOCALAPPDATA%\AppRoulette` の
  データをそのまま使います。
- exe 版は、ストアに公開する前の動作確認のために作っていたもので、今は作っていません。
  データベースの形式が変わったため、古い exe 版は使わないでください。

エラーのログは、保存の失敗や予期しない例外を、リリース版でも記録するためのものです。
1 MB を超えると `error.old.log` に移して、新しく書き始めます。
エラーが起きたときにウィンドウの上部に出る帯の **ログを開く** から開けます。
ストア版のログは、リダイレクトされない `LocalState` に置いています
（リダイレクト先だと、アプリからメモ帳などに渡したパスで開けないため）。

## アプリ名（日本語名と英語名）

アプリ名は、表示言語が日本語の場合は **かんたんルーレット**、それ以外の言語では **AppRoulette** です。
名前を変えるときは、次の 3 か所をそろえます。

| 表示される場所 | 名前を決めているところ | 言語の選び方 |
| --- | --- | --- |
| スタートメニュー、タスクバー、設定のアプリ一覧（ストア版） | `AppRoulette (Package)\Strings\<言語>\Resources.resw` の `AppDisplayName` | Windows の言語の設定。日本語が無い場合は、既定の言語（en-US）の名前 |
| ウィンドウのタイトル、「このアプリについて」 | `AppRoulette.Core\Services\AppDisplayName.cs` | 表示言語（`CultureInfo.CurrentUICulture`）が日本語かどうか |
| 日本語の文章の中の名前（バックアップのエラー、ライセンス表示など） | `AppDisplayName.JAPANESE` と、`tools\notices\build-notices.sh` | 常に日本語名 |

- `Package.appxmanifest` の `DisplayName` と `Description` は、`ms-resource:AppDisplayName` のように
  リソースを参照しています。マニフェストに名前を直接書かないでください。
- パッケージの既定の言語（`AppRoulette (Package).wapproj` の `DefaultLanguage`）は `en-US` です。
  日本語と英語以外の言語では、既定の言語の名前（AppRoulette）が使われます。
- データの保存先（`%LOCALAPPDATA%\AppRoulette`）、OneDrive のフォルダー（`Apps\AppRoulette`）、
  バックアップの識別名（`BackupSerializer.APP_NAME`）、パッケージ名（`F0C48714.AppRoulette`）は、
  英語名のまま変えません。変えると、既存のデータやバックアップを読めなくなります。

### Partner Center での名前の予約

パッケージに入れた名前は、言語ごとに Partner Center で予約済みの名前である必要があります。
予約していない名前があると、パッケージのアップロードでエラーになります。

1. Partner Center のアプリの **製品管理** → **アプリ名の管理** で、
   `かんたんルーレット` を追加で予約します（`AppRoulette` は予約済み）。
2. Visual Studio で **AppRoulette (Package)** を右クリックし、
   **公開** → **アプリケーションをストアと関連付ける** をやり直します。
   `Package.StoreAssociation.xml` の予約済みの名前の一覧が更新されます。
   - 関連付けのあとに `Package.appxmanifest` の `DisplayName` が `AppRoulette` に書き換わっていたら、
     `ms-resource:AppDisplayName` に戻します。
3. 申請の **ストア登録情報** で、言語ごとの **製品名** を選びます（日本語は かんたんルーレット、英語は AppRoulette）。
   パッケージが英語に対応したため、パッケージの言語に英語が加わります。
   英語の登録情報を用意しない場合は、**言語の追加と削除** で英語を外せます。

## バージョンの上げ方

「このアプリについて」には、パッケージのバージョンを表示します。
リリースのときは、次の 2 か所を同じバージョンにそろえてください。

| 場所 | 書き方の例 | 使われるところ |
| --- | --- | --- |
| `AppRoulette (Package)\Package.appxmanifest` の `Identity` の `Version` | `1.2.0.0` | パッケージと「このアプリについて」 |
| `AppRoulette\AppRoulette.csproj` の `<Version>` | `1.2.0` | アセンブリのバージョン（パッケージなしで動かすテストなど） |

- ストアに提出するパッケージは、4 つ目の数字（リビジョン）を 0 にする必要があります。
- 画面では、4 つ目の数字が 0 のときは省いて `1.2.0` のように表示します。

## リリースノート

バージョンごとの変更点は、[ReleaseNotes_ja.md](ReleaseNotes_ja.md)（日本語）と [ReleaseNotes.md](ReleaseNotes.md)（英語）に書きます。
「その他」タブの「リリースノート」で利用者が見るページと、Microsoft Store の「このバージョンの新機能」（listingData の `ReleaseNotes`）の文面を兼ねています。

- 新しいバージョンを上に足し、日本語と英語の両方を同じ内容にします。
- バージョンの見出しの下の本文は、GitHub のページでコピーボタンが出るように、バージョンごとに 1 つのコードブロック（` ```text `）に入れます。
- ストアには、コードブロックの中の本文を、そのまま貼り付けます。1,500 文字までです。
  ストアでは Markdown が効かないため、本文には箇条書き（`- `）のほかの記法（太字、リンク、見出しなど）を使いません。
- 配布済みのアプリも `main` のファイルを開きます。ファイルの名前と場所は変えません。
  プッシュするとすぐに利用者に見えるため、次のバージョンの節は、提出の準備のときに足します。

## ライセンス表示の更新

「ライセンス情報」ボタンで開く `AppRoulette\ThirdPartyNotices.txt` は、
アプリと一緒に配布するソフトウェアのライセンスを、原文のまま並べたものです。
NuGet パッケージを追加・更新したときや、.NET のランタイムを更新したときは、このファイルも更新してください。

ファイルは `tools\notices\build-notices.sh` で作ります。

1. スクリプトに書いてあるパッケージのバージョン（フォルダー名と、冒頭の一覧・各節の見出し）を、
   使っているバージョンに書き換えます。パッケージを追加したときは、節も追加します。
2. 一度ビルドして、NuGet のキャッシュにパッケージを取得しておきます。
3. Git Bash で、リポジトリのフォルダーから次を実行します。
   `AppRoulette\AppRoulette\ThirdPartyNotices.txt` が上書きされます。

   ```bash
   bash tools/notices/build-notices.sh
   ```

各節の取り出し元は次のとおりです。

- 各節の内容は、`%USERPROFILE%\.nuget\packages\<パッケージ名>\<バージョン>\` にある
  `LICENSE.txt`、`License.md`、`NOTICE.txt`、`ThirdPartyNotices.txt` などから取っています。
  .NET の節は `microsoft.netcore.app.runtime.win-x64` の `LICENSE.TXT` と `THIRD-PARTY-NOTICES.TXT` です。
- パッケージにライセンスファイルが無い Microsoft.Data.Sqlite と SQLitePCLRaw は、
  それぞれのリポジトリ（dotnet/efcore、ericsink/SQLitePCL.raw）の LICENSE を
  `tools\notices\licenses` に置いて、そこから取っています。
- Windows App SDK の付録は、`microsoft.windowsappsdk.base` の `NOTICE.txt` から取っています。
  SDK 全体の表示で、WinUI の部品の `NOTICE.txt` の内容も含んでいます。

## アイコンとパッケージ画像の作り直し

実行ファイル（`AppRoulette.exe`）とウィンドウのアイコン（`AppRoulette\AppRoulette\Copilot_20260614_202528.ico`）と、
ストア版のパッケージ画像（`AppRoulette\AppRoulette (Package)\Images`）は、
元画像 `docs\Copilot_20260614_202528.png`（背景あり、1024px）から、`tools\icon` のスクリプトで作っています。
どちらも System.Drawing を使うため、Windows PowerShell 5.1（`powershell`）で実行します。

1. 元画像から、透明背景の円形の画像（1024px）と ico を作ります。
   出力先には、作業用のフォルダーを指定します。

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\icon\build-icon.ps1 -OutDir $env:TEMP\AppRouletteIcon
   ```

   - `icon-master-1024.png`: 透明背景の円形の画像（次の手順で使います）
   - `AppRoulette.ico`: 16〜256px の 10 サイズを含む ico
   - `preview-small.png`、`preview-large.png`: 確認用のプレビュー
2. `AppRoulette.ico` を、`AppRoulette\AppRoulette\Copilot_20260614_202528.ico` に上書きコピーします。
3. パッケージ画像を作ります。`AppRoulette\AppRoulette (Package)\Images` の 67 枚が上書きされます。

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\icon\build-package-images.ps1 -MasterPath $env:TEMP\AppRouletteIcon\icon-master-1024.png -PreviewPath $env:TEMP\AppRouletteIcon\preview-package.png
   ```

- 元画像の円はわずかに横長の楕円なので、`build-icon.ps1` の引数（`-Cx`、`-Cy`、`-Rx`、`-Ry`）で
  中心と横・縦の半径を指定しています。元画像を差し替えるときは、これも合わせて変えます。
- 画像の種類や大きさを変えたときは、`Package.appxmanifest` の指定も合わせて確認してください。

## Windows App SDK の参照と更新

Windows App SDK は、メタパッケージ（`Microsoft.WindowsAppSDK`）ではなく、
使う部品のパッケージだけを参照しています。
使わない Windows ML や AI の DLL を、配布物に含めないためです。

| パッケージ | 役割 |
| --- | --- |
| `Microsoft.WindowsAppSDK.WinUI` | WinUI 3。依存先の Base、Foundation、InteractiveExperiences（ウィンドウや Composition）も入る |
| `Microsoft.WindowsAppSDK.Runtime` | ストア版を、フレームワーク パッケージ `Microsoft.WindowsAppRuntime.2` に依存させる |

- `AppRoulette.csproj` と `AppRoulette (Package).wapproj` の両方で、2 つを同じバージョンにそろえて参照します。
  そろっていないと、ストア版のビルドがエラーになります。
- Windows App SDK の API を新しく使うときは、その API がどの部品に入っているかを確かめます。
  上の依存先に無い部品（`Microsoft.WindowsAppSDK.AI` など）なら、そのパッケージを追加します。

更新するときは、部品のパッケージ（`microsoft.windowsappsdk.winui` など）の `license.txt` を開き、
題名が「ENGINEERING PREVIEW」になっていないか確かめてください。
2.0.1〜2.3.1 は Windows App SDK が安定版でも、WinUI の部品にプレビュー版のライセンス
（本番環境での使用と再配布を禁じるもの）が付いていました。2.4.0 以降は通常のライセンスです。

## ストア版のビルド

1. ソリューション エクスプローラーで **AppRoulette (Package)** を右クリックし、
   **公開** → **アプリ パッケージの作成** を選びます
   （英語版は Publish → Create App Packages）。
2. 配布方法で **Microsoft Store (新しいアプリ名を使用)** を選び、
   Partner Center にサインインして、予約済みのアプリ名を選びます。
   - 手元の PC で試すだけなら **サイドローディング** を選びます。
     この場合は証明書による署名が必要です。
3. 作るアーキテクチャ（x64 / x86 / ARM64）にチェックを入れ、
   構成を **Release** にして **作成** を押します。
4. `AppRoulette\AppRoulette (Package)\AppPackages\` にできた
   `.msixupload` を Partner Center にアップロードします。
   最後に出る「Windows アプリ認定キット」も実行しておくと、
   提出前に問題を見つけられます。

### 提出オプションに入れる文

Partner Center の **提出オプション** の 2 つの欄に入れる文です。
入力した文が消えていたら、ここからそのまま貼り付けます。
審査をする人が読むため、どちらも英語で書きます。

#### 認定の注意事項

```text
AppRoulette is a desktop app (WinUI 3 / .NET 10) that spins a wheel to pick one item at random from a list the user makes. No account or sign-in is required, and there are no in-app purchases or ads. The app works offline. Only sync and the links below need an internet connection.

HOW TO TEST
1. Start the app. On the first start, it has three sample lists: "Today's Lunch", "Rock Paper Scissors", and "Dice (1-6)".
2. Select "Spin" in the center. The wheel spins, and the result appears when it stops. Select "OK" to close it.
3. To make your own list, select "Add List" on the right, open the "Text" tab in the center, type one item per line, and select "Spin".

SYNC (OPTIONAL)
- Sync ("Data" tab > "Sync to") saves the lists and spin history as files in the app's own folder in the user's OneDrive or iCloud Drive. The OneDrive app or iCloud for Windows uploads them. The app itself does not sign in or connect to any web service, and nothing is sent to the developer.
- OneDrive is selected by default. If OneDrive is set up on the PC, sync starts automatically. If not, the status shows "OneDrive was not found on this PC. Sign in to OneDrive." This is expected, and the rest of the app works normally.
- "iCloud Drive" also needs iCloud for Windows and AppRoulette on an iPhone or iPad, which creates the folder first. Without them, the app shows what to set up. This is also expected.

LINKS
"User guide", "Release notes", and "More apps" ("Other" tab > "App Info") open web pages in the default browser. "Rate this app" opens the Microsoft Store.
```

- 2,000 文字以内に収めます。上の文は 1,557 文字です。
- ボタンやタブの英語の名前、最初に入っているリスト、同期の動きを変えたときは、この文も直します。

#### 制限付き機能（runFullTrust）の理由

パッケージに `runFullTrust` の権限があるため、**制限付き機能** の欄で、使う理由の入力を求められます。

```text
This is a desktop app (WinUI 3 / .NET 10), not a UWP app. runFullTrust is required to run its desktop executable in the MSIX package. It is a roulette app that picks an item at random from lists the user makes. The only files it reads and writes are its own app data, CSV and backup files the user chooses, and, for sync, its own folder in the user's OneDrive or iCloud Drive. It does not require administrator privileges.
```

- 入力欄は 500 文字までです（改行も 1 文字と数えます）。上の文は 422 文字です。
- ファイルを読み書きする場所や、`Package.appxmanifest` の権限（`Capabilities`）を変えたときは、この文も直します。

## CI（GitHub Actions）

`.github/workflows/build.yml` で、次のときに Windows 上でビルドとテストを行います。

- `main` と `product*` ブランチへのプッシュ
- `main` へのプルリクエスト
- Actions 画面からの手動実行（Run workflow）

| ステップ | 内容 |
| --- | --- |
| テスト | `AppRoulette.Tests` をビルドして実行する |

ストア版のパッケージ（wapproj）は Visual Studio の MSBuild が必要なため、
CI ではビルドしていません。

## 注意点

- **trim を有効にしない**:
  `AppRoulette.csproj` では `PublishTrimmed` を `False` にしています。
  trim を有効にすると、起動時のデータ読み込みが動かずデータが空で表示されるほか、
  リフレクションを使う JSON シリアル化が無効になり、ウィンドウ位置の保存や
  OneDrive 同期が動きません。ストア版にも同じ影響があります。
- **既存の発行プロファイルを変更しない**:
  `Properties\PublishProfiles\win-*.pubxml` はストア版のパッケージ作成で使われます。
  パッケージなしで動かすための設定（`WindowsPackageType=None` など）を
  ここに入れないでください。
- **`bin` の exe を直接起動しない**:
  通常のビルド出力（`bin\...\AppRoulette.exe`）はパッケージ用のため、
  直接起動すると「クラスが登録されていません」で落ちます。
  動かすときは **AppRoulette (Package)** から起動します。
- **デバッグ実行する版とストアからインストールした版は、同じパッケージになる**:
  ストアと関連付けたため、Visual Studio でデバッグ実行する版も、
  ストアからインストールした版も、パッケージ名は `F0C48714.AppRoulette` です。
  同じ PC に両方を入れることはできず、データの保存先も同じフォルダーになります。
  ストア版をインストールした PC でデバッグ実行すると、配置に失敗したり、
  ストア版のアンインストールを求められたりすることがあります。
  アンインストールするとそのデータ（パッケージのフォルダー）も消えるので、
  先にアプリの **バックアップ保存** で、すべてのリストを保存しておいてください。
