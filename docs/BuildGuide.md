# ビルド方法（開発者向け）

このドキュメントは、かんたんルーレット（AppRoulette）をストア版と exe 版のそれぞれで
ビルドする方法をまとめたものです。

## 2 つの版の違い

| | ストア版 | exe 版 |
| --- | --- | --- |
| 形式 | MSIX パッケージ | パッケージなし（unpackaged） |
| ビルドに使うプロジェクト | `AppRoulette (Package)` | `AppRoulette` |
| 出力 | `.msixupload` | exe を含むフォルダー（約 225 MB） |
| 配布先の PC に必要なもの | なし（ストアからインストール） | なし（.NET と Windows App SDK を同梱） |
| データの保存先 | `%LOCALAPPDATA%\Packages\<パッケージ名>\LocalCache\Local\AppRoulette` | `%LOCALAPPDATA%\AppRoulette` |
| エラーのログ | `%LOCALAPPDATA%\Packages\<パッケージ名>\LocalState\logs\error.log` | `%LOCALAPPDATA%\AppRoulette\logs\error.log` |

どちらもコード上は `%LOCALAPPDATA%\AppRoulette` に保存します。
ストア版は MSIX が書き込み先をパッケージ専用のフォルダーに
リダイレクトするため、2 つの版でデータは共有されません。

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

「このアプリについて」に表示するバージョンは、版によって読み取る場所が違います。
リリースのときは、次の 2 か所を同じバージョンにそろえてください。

| | 読み取る場所 | 書き方の例 |
| --- | --- | --- |
| ストア版 | `AppRoulette (Package)\Package.appxmanifest` の `Identity` の `Version` | `1.1.0.0` |
| exe 版 | `AppRoulette\AppRoulette.csproj` の `<Version>` | `1.1.0` |

- ストアに提出するパッケージは、4 つ目の数字（リビジョン）を 0 にする必要があります。
- 画面では、4 つ目の数字が 0 のときは省いて `1.1.0` のように表示します。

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

exe とウィンドウのアイコン（`AppRoulette\AppRoulette\Copilot_20260614_202528.ico`）と、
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

## exe 版のビルド

exe 版の設定は、発行プロファイル
`AppRoulette\AppRoulette\Properties\PublishProfiles\exe-win-x64.pubxml`
にまとめています。

### Visual Studio から

1. ソリューション エクスプローラーで **AppRoulette** プロジェクトを右クリックし、
   **発行** を選びます。
2. プロファイルの一覧から **exe-win-x64** を選び、**発行** を押します。
3. `D:\OneDrive\Tool\AppRoulette` に出力されます。

- 出力先の exe を起動中だと上書きに失敗するので、閉じてから発行します。
- 出力先を変えるときは、発行画面でプロファイルの **場所** を編集するか、
  pubxml の `PublishDir` を書き換えます。
- 発行画面ではストア版用の `win-x64` などのプロファイルも並びますが、
  exe 版には **exe-win-x64** を使います。

### コマンドラインから

Visual Studio の **表示** → **ターミナル** などで、
ソリューションのフォルダーから次を実行しても同じものができます。

```powershell
dotnet publish AppRoulette\AppRoulette\AppRoulette.csproj -c Release -p:Platform=x64 -p:PublishProfile=exe-win-x64
```

プロファイルを使わずに、すべてのプロパティを直接指定することもできます。

```powershell
dotnet publish AppRoulette\AppRoulette\AppRoulette.csproj -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -p:SelfContained=true -p:EnableMsixTooling=true -o D:\OneDrive\Tool\AppRoulette
```

ARM64 版を作るときは `win-x64` / `x64` を `win-arm64` / `ARM64` に、
x86 版を作るときは `win-x86` / `x86` に変えます。

### 各プロパティの役割

ストア版のビルドに影響しないよう、exe 版の設定は csproj に書かず、
発行プロファイル（またはコマンドライン）で指定しています。

| プロパティ | 役割 | 指定しなかったときの症状 |
| --- | --- | --- |
| `WindowsPackageType=None` | MSIX なしで起動できるようにする | 起動直後に「クラスが登録されていません」（REGDB_E_CLASSNOTREG）で落ちる |
| `WindowsAppSDKSelfContained=true` | Windows App SDK のランタイムを同梱する | 配布先の PC に Windows App Runtime のインストールが必要になる |
| `SelfContained=true` | .NET ランタイムを同梱する | 配布先の PC に .NET のインストールが必要になる |
| `EnableMsixTooling=true` | コンパイル済みの XAML（`AppRoulette.pri`）を出力先にコピーする | 起動後に `XamlParseException` で落ちる |

### 配布するとき

- exe 単体では動きません。出力フォルダーごと zip にして配布します。
- 署名していないため、ダウンロードした exe を実行すると
  Windows SmartScreen の警告が出ます。

## CI（GitHub Actions）

`.github/workflows/build.yml` で、次のときに Windows 上でビルドとテストを行います。

- `main` と `product*` ブランチへのプッシュ
- `main` へのプルリクエスト
- Actions 画面からの手動実行（Run workflow）

| ステップ | 内容 |
| --- | --- |
| テスト | `AppRoulette.Tests` をビルドして実行する |
| exe 版の発行 | `exe-win-x64` プロファイルで発行する（出力先は `-o` で上書き） |
| アーティファクトの保存 | 発行した exe 版を `AppRoulette-win-x64` として 14 日間保存する |

CI で作った exe 版は、Actions の実行結果のページにある
**Artifacts** からダウンロードできます。

ストア版のパッケージ（wapproj）は Visual Studio の MSBuild が必要なため、
CI ではビルドしていません。

## デバッグ版とストア版を同じ PC で使う

Visual Studio でデバッグ実行する版（Debug 構成）は、ストアからインストールした版と別のパッケージにしています。
同じ PC に両方を入れられ、リストなどのデータも共有しません。

| | ストア版（Release 構成） | デバッグ版（Debug 構成） |
| --- | --- | --- |
| パッケージ名 | `F0C48714.AppRoulette` | `F0C48714.AppRoulette.Debug` |
| スタートメニューなどの表示名 | かんたんルーレット / AppRoulette | かんたんルーレット (Debug) / AppRoulette (Debug) |
| ウィンドウのタイトル | かんたんルーレット / AppRoulette | 末尾に ` (Debug)` が付く |
| データの保存先 | `%LOCALAPPDATA%\Packages\F0C48714.AppRoulette_97pagdhhke8ew\...` | `%LOCALAPPDATA%\Packages\F0C48714.AppRoulette.Debug_97pagdhhke8ew\...` |
| OneDrive の同期フォルダー | `%OneDrive%\Apps\AppRoulette` | `%OneDrive%\Apps\AppRoulette.Debug` |

- パッケージ名と表示名は、`AppRoulette (Package).wapproj` の `_WriteDebugAppxManifest` ターゲットで変えています。
  Debug 構成のときだけ、`Package.appxmanifest` を `obj\<プラットフォーム>\Debug\DebugManifest` にコピーして
  `Identity` の `Name`、`PhoneProductId`、表示名を書き換え、それをマニフェストとして使います。
  `Package.appxmanifest` そのものと、Release 構成のパッケージは変わりません。
- デバッグ版の表示名は、`Strings\<言語>\Resources.resw` の `AppDisplayNameDebug` です。
- OneDrive の同期フォルダーは、`MainWindow.xaml.cs` の `CreateCloudSyncService` で、
  `DEBUG` のときだけ `OneDriveFolderSyncService.DEBUG_APP_FOLDER_RELATIVE_PATH` に変えています。
  同じフォルダーを使うと、グループ ID が同じリストどうしが上書きし合うためです。
- この仕組みを入れる前にデバッグ実行したときのデータは、ストア版と同じ
  `F0C48714.AppRoulette_97pagdhhke8ew` のフォルダーにあります（ストア版のデータと同じものです）。
  デバッグ版は、空のデータから始まります。
  ストア版のリストを試しに使いたいときは、ストア版の **バックアップ保存** で保存したファイルを、
  デバッグ版の **バックアップ復元** で読み込みます。

## デバッグ版のデータを exe 版へコピーする

Visual Studio でデバッグ実行したときのデータは、パッケージ専用のフォルダーにあります。
アプリを閉じてから、PowerShell で次を実行します。

```powershell
$src = "$env:LOCALAPPDATA\Packages\F0C48714.AppRoulette.Debug_97pagdhhke8ew\LocalCache\Local\AppRoulette"
$dst = "$env:LOCALAPPDATA\AppRoulette"
New-Item -ItemType Directory -Force $dst | Out-Null
Copy-Item "$src\*" $dst -Force
```

- パッケージ フォルダー名は「パッケージ名（`Identity` の `Name`）」と
  「`Publisher` から計算される値」を `_` でつないだものです。
  PowerShell の `Get-AppxPackage -Name F0C48714.AppRoulette*` でも確認できます（`PackageFamilyName`）。
- ストアからインストールした版のデータをコピーするときは、
  `$src` のフォルダー名を `F0C48714.AppRoulette_97pagdhhke8ew` に変えます。
- ストアと関連付ける前のデバッグ版のデータは、
  `91d0b9ad-65b1-4502-ac9c-d13dc83c4750_zegbcpgrcgmda` のフォルダーに残っています。
  そのデータをコピーするときは、`$src` のフォルダー名をこちらに変えます。
- コピー先に既にデータがある場合は上書きされます。必要なら先にバックアップします。
- `LocalCache` と同じ階層の `LocalState` にあるのはエラーのログ（`logs\error.log`）で、コピーは不要です。
  関連付け前のフォルダーの `LocalState\roulette.db` は、以前の保存場所に残った古いファイルです。
- コピーは 1 回限りです。その後はそれぞれの版が別々にデータを更新します。

## 注意点

- **trim を有効にしない**:
  `AppRoulette.csproj` では `PublishTrimmed` を `False` にしています。
  trim を有効にすると、起動時のデータ読み込みが動かずデータが空で表示されるほか、
  リフレクションを使う JSON シリアル化が無効になり、ウィンドウ位置の保存や
  OneDrive 同期が動きません。ストア版にも同じ影響があります。
- **既存の発行プロファイルを変更しない**:
  `Properties\PublishProfiles\win-*.pubxml` はストア版のパッケージ作成で使われます。
  exe 版の設定をここに入れないでください。
- **`bin` の exe を直接起動しない**:
  通常のビルド出力（`bin\...\AppRoulette.exe`）はパッケージ用のため、
  直接起動すると「クラスが登録されていません」で落ちます。
  exe 版は上のコマンドで発行したものを使います。
- **版を切り替えたらリビルドする**:
  exe 版とストア版は同じ `bin` / `obj` フォルダーを使います。
  exe 版を発行した後にストア版を作るときは、念のためリビルドしてください。
- **Debug 構成でストア用のパッケージを作らない**:
  Debug 構成では、パッケージ名と表示名がデバッグ版のものになります（「デバッグ版とストア版を同じ PC で使う」を参照）。
  ストアに提出するパッケージは、必ず Release 構成で作ります。
