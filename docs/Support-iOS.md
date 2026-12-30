# かんたんルーレット（AppRoulette）iPhone・iPad・Apple Watch・Apple TV 版 サポート / Support for iPhone, iPad, Apple Watch, and Apple TV

[日本語](#日本語) | [English](#english)

## 日本語

「かんたんルーレット」は、項目を入れて回すだけのルーレットのアプリです。iPhone・iPad・Apple Watch・Apple TV 版と Windows 版があり、同期を使うと、どの端末でも同じルーレットを使えます。

- 対応している端末: iPhone（iOS 18.0 以降）、iPad（iPadOS 18.0 以降）、Apple Watch（watchOS 11.0 以降。iPhone とペアリングして使います）、Apple TV（tvOS 18.0 以降。iPhone か iPad の本アプリといっしょに使います）
- 対応している言語: 日本語、英語
- プライバシーポリシー: [PrivacyPolicy-iOS.md](PrivacyPolicy-iOS.md)
- リリースノート: [ReleaseNotes-iOS_ja.md](ReleaseNotes-iOS_ja.md)

### 基本の使い方

- 一覧の「＋」で、新しいルーレットを作るか、テンプレート（今日のランチ、じゃんけん、サイコロ）から作ります
- ルーレットを開き、「回す」ボタン、ホイールのタップ、iPhone・iPad を振る、のどれかで回します。iPad でキーボードをつないでいるときは、スペースキーでも回せます（⌘N で新しいルーレット、⌘, で設定）
- 「編集」で、名前と項目（30 個まで）、項目ごとの重み（1〜5。大きいほど当たりやすい）、「当たったら除外」を変えます
- 項目は「テキストで編集」で、1 行に 1 つずつ「名前,重み」の形でまとめて入力できます
- 右上の時計のボタンで、そのルーレットの履歴を見られます

### Apple Watch で使う

- iPhone に本アプリを入れると、ペアリングしている Apple Watch にも入れられます（Apple Watch の「App Store」か、iPhone の「Watch」アプリから）
- iPhone で作ったルーレットが Apple Watch に届きます。ルーレットを開き、ホイールのタップ、Digital Crown を勢いよく回す、手首を振る、のどれかで回します。回っている間と止まったときに、触覚で知らせます（効果音は鳴りません）
- ルーレットの画面の下の「編集」で、「当たったら除外」と、項目ごとの有効と重みを変えられます。項目の追加、名前の変更、並べ替えは iPhone で行います
- iPhone が近くになくても回したり変えたりできます。結果と変更は、次に iPhone とつながったときに iPhone に届きます
- Apple Watch の一覧の右上の歯車で、「振って回す」と「触覚」をオフにできます

### Apple TV で使う

- Apple TV の「App Store」で本アプリを入れます。Apple TV で、iPhone・iPad と同じ Apple アカウントで iCloud にサインインしておいてください
- Apple TV で本アプリを開いたあと、iPhone か iPad で本アプリを開くと、ルーレットが Apple TV に届きます
- ルーレットを開き、「回す」を押す、Siri Remote のタッチ面を左右にスワイプする、再生／一時停止ボタンを押す、のどれかで回します。回っている間と止まったときに効果音が鳴ります
- ルーレットの作成と編集は、iPhone か iPad で行います。Apple TV では、「除外中」の横の「リセット」で除外した項目を戻せます
- Apple TV で回した結果と除外は、iPhone か iPad の本アプリを通して、ほかの端末にも届きます

### 困ったとき

**効果音が鳴らない**
iPhone・iPad が消音モードのときは鳴りません。「設定」の「効果音」が ON かも確かめてください。

**振っても回らない**
「設定」の「振って回す」が ON か確かめてください。振って回せるのは、ルーレットの画面を開いているときだけです。

**項目の左の丸（有効）を外せない**
有効な項目が 3 つ以上あるときだけ外せます。

**Apple Watch にルーレットが出ない**
Apple Watch の画面に「iPhone でルーレットのアプリを開くと、ここにルーレットが出ます。」と出ているときは、iPhone で本アプリを開いてしばらく待ってください。「iPhone のルーレットのアプリをアップデートしてください」と出ているときは、iPhone の本アプリを最新にしてください。

**Apple Watch で変えた内容が iPhone に出ない**
iPhone と Apple Watch がつながっているか確かめ、iPhone で本アプリを開いてください。Apple Watch で変えたあとに、同じルーレットを iPhone で変えた場合は、iPhone の内容が使われます（回した結果は残ります）。

**Apple TV にルーレットが出ない**
Apple TV と iPhone・iPad が、同じ Apple アカウントで iCloud にサインインしているか確かめてください。「iPhone か iPad でアプリを開いてください」と出ているときは、iPhone か iPad で本アプリを開いて、しばらく待ってください。「Apple TV のこのアプリを更新してください」と出ているときは、Apple TV の本アプリを最新にしてください。

**Apple TV で回した結果がほかの端末に出ない**
Apple TV の結果は、iPhone か iPad の本アプリが iCloud から読み取って、ほかの端末に伝えます。iPhone か iPad で本アプリを開いてください。Apple TV がネットワークにつながっていない間に回した結果は、つながったあとに送られます。

**Apple TV の一覧が、iPhone のものと iPad のもので入れ替わる**
iPhone と iPad の両方で本アプリを使っていて、2 台のルーレットが違うときに起こります。「設定」→「同期」で、2 台とも OneDrive か iCloud Drive の同じほうを選び、同期をオンにしてください。OneDrive の場合は、2 台とも同じ Microsoft アカウントでサインインしてください。2 台が同じ内容になり、Apple TV の一覧もそろいます。

**「当たったら除外」で外れた項目を戻したい**
ルーレットの画面の「除外中」の横の「リセット」で、まとめて戻せます。

**同期の設定のしかた**
「設定」→「同期」で、同期先を選びます。
- OneDrive: 個人用の Microsoft アカウントでサインインします。ファイルは OneDrive の「アプリ」›「AppRoulette」›「sync」に置かれます
- iCloud Drive: iPhone・iPad の「設定」で iCloud にサインインし、iCloud Drive をオンにしておきます。ファイルは iCloud Drive の「AppRoulette」›「sync」に置かれます。Windows 版で iCloud Drive を使うときは、先に iPhone か iPad で iCloud Drive の同期をオンにしてから、Windows に「Windows 用 iCloud」を入れてください

Apple Watch は、ペアリングしている iPhone を通して同期します。Apple TV は、iPhone か iPad を通して同期します。Apple Watch と Apple TV には同期の設定はありません。

**ほかの端末で変えた内容が出てこない**
「設定」→「同期」の「今すぐ同期」を押してください。アプリを開いている間は、1 分ごとにも同期します。iCloud Drive は、ほかの端末に届くまで数分かかることがあります。

**「ほかの端末で削除？」と表示された**
長いあいだ同期していなかった間に、ほかの端末で削除された可能性があるルーレットです。削除するか、この端末から戻すかを選んでください。「あとで」を選ぶと、次にアプリを開いたときなどにもう一度聞きます。「設定」→「同期」の「選んでいないルーレット」からも選べます。

**Windows 版とデータを受け渡したい（同期を使わない場合）**
「設定」→「バックアップを書き出す」でできるファイルは、Windows 版のバックアップと同じ形式です。読み込むと、今のルーレットがすべて置き換わります（履歴は含みません）。項目だけなら、編集画面の「…」から CSV で受け渡せます。

**iPhone・iPad を買い替えるとき**
同期を使っていない場合は、iCloud バックアップなどで新しい端末に移せます。同期を使っている場合は、新しい端末で同じ同期先を選べば、同じルーレットになります（同期の設定はバックアップに含まれないので、もう一度選んでください）。

### アプリの情報

iPhone・iPad の「設定」のいちばん下の「アプリの情報」から、次のものを開けます。

| 項目 | 内容 |
| --- | --- |
| プライバシーポリシー | 情報の取り扱いを表示します |
| リリースノート | これまでのバージョンの変更点を Web ブラウザーで表示します |
| ほかのアプリ | このアプリの開発者が作ったほかのアプリを表示します |
| アプリを評価する | App Store のレビューを書く画面を開きます |
| バージョン | 使っているアプリのバージョンです |

### お問い合わせ

不具合の報告やご質問は、[GitHub の Issues](https://github.com/SystemAzmax/AppRoulette/issues) でお受けします。

- 書き込むには、GitHub のアカウント（無料）が必要です
- Issues は誰でも読めます。メールアドレスや名前などの個人情報は書かないでください
- iPhone・iPad・Apple Watch・Apple TV 版についての内容は、タイトルの先頭に「[iPhone]」と付けてください（iPad、Apple Watch、Apple TV のときも同じです）

## English

AppRoulette is a simple spinning wheel app: add your choices and spin. It's available for iPhone, iPad, Apple Watch, Apple TV, and Windows, and with sync you can use the same roulettes on all of them.

- Requirements: iPhone with iOS 18.0 or later, iPad with iPadOS 18.0 or later, Apple Watch with watchOS 11.0 or later (paired with an iPhone), Apple TV with tvOS 18.0 or later (used together with the app on your iPhone or iPad)
- Languages: English, Japanese
- Privacy policy: [PrivacyPolicy-iOS.md](PrivacyPolicy-iOS.md#english)
- Release notes: [ReleaseNotes-iOS.md](ReleaseNotes-iOS.md)

### Basics

- Tap + in the list to create a new roulette, or start from a template (Today's Lunch, Rock Paper Scissors, Dice).
- Open a roulette and spin it with the Spin button, by tapping the wheel, or by shaking your iPhone or iPad. On iPad with a keyboard, you can also press Space to spin (Command-N for a new roulette, Command-Comma for Settings).
- Tap Edit to change the name, the items (up to 30), each item's weight (1 to 5; higher means more likely to win), and Remove Winners.
- With Edit as Text, you can enter items all at once, one per line, as "Name,Weight".
- Tap the clock button at the top right to see the roulette's history.

### Using Apple Watch

- When AppRoulette is on your iPhone, you can also install it on your paired Apple Watch (from the App Store on Apple Watch, or from the Watch app on your iPhone).
- Roulettes you create on your iPhone appear on your Apple Watch. Open a roulette and spin it by tapping the wheel, turning the Digital Crown quickly, or shaking your wrist. Your wrist is tapped as the wheel turns and when it stops (no sound effects).
- Tap Edit at the bottom of the roulette screen to change Remove Winners and each item's on/off and weight. Add, rename, and reorder items on your iPhone.
- You can spin and make changes even when your iPhone isn't nearby. The results and changes reach your iPhone the next time they're connected.
- Tap the gear at the top right of the list on Apple Watch to turn off Shake to Spin and Haptics.

### Using Apple TV

- Install AppRoulette from the App Store on Apple TV. Sign in to iCloud on Apple TV with the same Apple Account as your iPhone or iPad.
- After you open AppRoulette on Apple TV, open it on your iPhone or iPad, and your roulettes appear on Apple TV.
- Open a roulette and spin it by pressing Spin, swiping left or right on the Siri Remote's touch surface, or pressing the Play/Pause button. Sound effects play as the wheel turns and when it stops.
- Create and edit roulettes on your iPhone or iPad. On Apple TV, you can bring removed items back with Reset next to "Removed".
- Results and removed items from Apple TV reach your other devices through AppRoulette on your iPhone or iPad.

### Troubleshooting

**Sound effects don't play**
Sound effects aren't played while your iPhone or iPad is in Silent Mode. Also check that Sound Effects is on in Settings.

**Shaking doesn't spin the wheel**
Check that Shake to Spin is on in Settings. Shaking works only while a roulette screen is open.

**I can't turn off an item (the circle on the left)**
You can turn off items only while three or more items are on.

**My roulettes don't appear on Apple Watch**
If Apple Watch shows "Open AppRoulette on your iPhone to show your roulettes here.", open AppRoulette on your iPhone and wait a moment. If it asks you to update AppRoulette on your iPhone, update it to the latest version.

**Changes made on Apple Watch don't appear on my iPhone**
Check that your iPhone and Apple Watch are connected, and open AppRoulette on your iPhone. If you change a roulette on Apple Watch and then change the same roulette on your iPhone, the iPhone's version is kept (spin results are kept).

**My roulettes don't appear on Apple TV**
Check that Apple TV and your iPhone or iPad are signed in to iCloud with the same Apple Account. If Apple TV shows "Open the App on Your iPhone or iPad", open AppRoulette on your iPhone or iPad and wait a moment. If it asks you to update the app on Apple TV, update it to the latest version.

**Spins on Apple TV don't appear on my other devices**
AppRoulette on your iPhone or iPad reads the results from Apple TV in iCloud and passes them to your other devices. Open AppRoulette on your iPhone or iPad. Spins made while Apple TV isn't connected to the network are sent after it reconnects.

**The list on Apple TV switches between the roulettes on my iPhone and my iPad**
This happens when you use the app on both an iPhone and an iPad and their roulettes are different. In Settings › Sync, turn on sync on both devices, using the same service (OneDrive or iCloud Drive) on each. For OneDrive, sign in with the same Microsoft account on both. They'll then have the same roulettes, and so will Apple TV.

**I want items removed by Remove Winners back**
Tap Reset next to "Removed" on the roulette screen to bring them all back.

**How do I set up sync?**
Go to Settings > Sync and choose where to sync.
- OneDrive: Sign in with a personal Microsoft account. Files are kept in Apps › AppRoulette › sync in your OneDrive.
- iCloud Drive: Sign in to iCloud and turn on iCloud Drive in the Settings app on your iPhone or iPad. Files are kept in AppRoulette › sync in iCloud Drive. To use iCloud Drive with the Windows app, turn on iCloud Drive sync on your iPhone or iPad first, then install iCloud for Windows on your PC.

Apple Watch syncs through your paired iPhone, and Apple TV syncs through your iPhone or iPad. There are no sync settings on Apple Watch or Apple TV.

**Changes made on another device don't appear**
Tap Sync Now in Settings > Sync. While the app is open, it also syncs every minute. With iCloud Drive, changes can take a few minutes to reach your other devices.

**"Deleted Elsewhere?" appears**
These roulettes may have been deleted on another device while this device hadn't synced for a long time. Choose whether to delete them or restore them from this device. If you choose Later, you'll be asked again, for example the next time you open the app. You can also choose from Roulettes Awaiting Your Choice in Settings > Sync.

**I want to move data to or from the Windows app without sync**
Settings > Export Backup creates a file in the same format as the Windows app's backups. Importing a backup replaces all your current roulettes (history isn't included). To move only items, use CSV from the … menu on the edit screen.

**I'm getting a new iPhone or iPad**
If you don't use sync, move your data with iCloud Backup or another device backup. If you use sync, choose the same sync destination on your new device to get the same roulettes (sync settings aren't included in backups, so choose it again).

### App Information

At the bottom of Settings on iPhone and iPad, App Information has the following.

| Item | What it does |
| --- | --- |
| Privacy Policy | Shows how your information is handled. |
| Release Notes | Shows what changed in each version in your web browser. |
| More Apps | Shows other apps by this app's developer. |
| Rate This App | Opens the page for writing a review in the App Store. |
| Version | The version of the app you're using. |

### Contact

For bug reports and questions, please use [GitHub Issues](https://github.com/SystemAzmax/AppRoulette/issues).

- You need a (free) GitHub account to post.
- Issues are public. Please don't include personal information such as your email address or name.
- For the iPhone, iPad, Apple Watch, or Apple TV app, please start the title with "[iPhone]" (the same for iPad, Apple Watch, and Apple TV).
