# かんたんルーレット（AppRoulette）iPhone 版 サポート / Support for iPhone

[日本語](#日本語) | [English](#english)

## 日本語

「かんたんルーレット」は、項目を入れて回すだけのルーレットのアプリです。iPhone 版と Windows 版があり、同期を使うと、どちらでも同じルーレットを使えます。

- 対応している端末: iPhone（iOS 18.0 以降）
- 対応している言語: 日本語、英語
- プライバシーポリシー: [PrivacyPolicy-iOS.md](PrivacyPolicy-iOS.md)

### 基本の使い方

- 一覧の「＋」で、新しいルーレットを作るか、テンプレート（今日のランチ、じゃんけん、サイコロ）から作ります
- ルーレットを開き、「回す」ボタン、ホイールのタップ、iPhone を振る、のどれかで回します
- 「編集」で、名前と項目（30 個まで）、項目ごとの重み（1〜5。大きいほど当たりやすい）、「当たったら除外」を変えます
- 項目は「テキストで編集」で、1 行に 1 つずつ「名前,重み」の形でまとめて入力できます
- 右上の時計のボタンで、そのルーレットの履歴を見られます

### 困ったとき

**効果音が鳴らない**
iPhone が消音モードのときは鳴りません。「設定」の「効果音」が ON かも確かめてください。

**振っても回らない**
「設定」の「振って回す」が ON か確かめてください。振って回せるのは、ルーレットの画面を開いているときだけです。

**項目の左の丸（有効）を外せない**
有効な項目が 3 つ以上あるときだけ外せます。

**「当たったら除外」で外れた項目を戻したい**
ルーレットの画面の「除外中」の横の「リセット」で、まとめて戻せます。

**同期の設定のしかた**
「設定」→「同期」で、同期先を選びます。
- OneDrive: 個人用の Microsoft アカウントでサインインします。ファイルは OneDrive の「アプリ」›「AppRoulette」›「sync」に置かれます
- iCloud Drive: iPhone の「設定」で iCloud にサインインし、iCloud Drive をオンにしておきます。ファイルは iCloud Drive の「AppRoulette」›「sync」に置かれます。Windows 版で iCloud Drive を使うときは、先に iPhone で iCloud Drive の同期をオンにしてから、Windows に「Windows 用 iCloud」を入れてください

**ほかの端末で変えた内容が出てこない**
「設定」→「同期」の「今すぐ同期」を押してください。アプリを開いている間は、1 分ごとにも同期します。iCloud Drive は、ほかの端末に届くまで数分かかることがあります。

**「ほかの端末で削除？」と表示された**
長いあいだ同期していなかった間に、ほかの端末で削除された可能性があるルーレットです。削除するか、この iPhone から戻すかを選んでください。「あとで」を選ぶと、次にアプリを開いたときなどにもう一度聞きます。「設定」→「同期」の「選んでいないルーレット」からも選べます。

**Windows 版とデータを受け渡したい（同期を使わない場合）**
「設定」→「バックアップを書き出す」でできるファイルは、Windows 版のバックアップと同じ形式です。読み込むと、今のルーレットがすべて置き換わります（履歴は含みません）。項目だけなら、編集画面の「…」から CSV で受け渡せます。

**iPhone を買い替えるとき**
同期を使っていない場合は、iCloud バックアップなどで新しい iPhone に移せます。同期を使っている場合は、新しい iPhone で同じ同期先を選べば、同じルーレットになります（同期の設定はバックアップに含まれないので、もう一度選んでください）。

### お問い合わせ

不具合の報告やご質問は、[GitHub の Issues](https://github.com/SystemAzmax/AppRoulette/issues) でお受けします。

- 書き込むには、GitHub のアカウント（無料）が必要です
- Issues は誰でも読めます。メールアドレスや名前などの個人情報は書かないでください
- iPhone 版についての内容は、タイトルの先頭に「[iPhone]」と付けてください

## English

AppRoulette is a simple spinning wheel app: add your choices and spin. It's available for iPhone and Windows, and with sync you can use the same roulettes on both.

- Requirements: iPhone with iOS 18.0 or later
- Languages: English, Japanese
- Privacy policy: [PrivacyPolicy-iOS.md](PrivacyPolicy-iOS.md#english)

### Basics

- Tap + in the list to create a new roulette, or start from a template (Today's Lunch, Rock Paper Scissors, Dice).
- Open a roulette and spin it with the Spin button, by tapping the wheel, or by shaking your iPhone.
- Tap Edit to change the name, the items (up to 30), each item's weight (1 to 5; higher means more likely to win), and Remove Winners.
- With Edit as Text, you can enter items all at once, one per line, as "Name,Weight".
- Tap the clock button at the top right to see the roulette's history.

### Troubleshooting

**Sound effects don't play**
Sound effects aren't played while your iPhone is in Silent Mode. Also check that Sound Effects is on in Settings.

**Shaking doesn't spin the wheel**
Check that Shake to Spin is on in Settings. Shaking works only while a roulette screen is open.

**I can't turn off an item (the circle on the left)**
You can turn off items only while three or more items are on.

**I want items removed by Remove Winners back**
Tap Reset next to "Removed" on the roulette screen to bring them all back.

**How do I set up sync?**
Go to Settings > Sync and choose where to sync.
- OneDrive: Sign in with a personal Microsoft account. Files are kept in Apps › AppRoulette › sync in your OneDrive.
- iCloud Drive: Sign in to iCloud and turn on iCloud Drive in the iPhone Settings app. Files are kept in AppRoulette › sync in iCloud Drive. To use iCloud Drive with the Windows app, turn on iCloud Drive sync on your iPhone first, then install iCloud for Windows on your PC.

**Changes made on another device don't appear**
Tap Sync Now in Settings > Sync. While the app is open, it also syncs every minute. With iCloud Drive, changes can take a few minutes to reach your other devices.

**"Deleted Elsewhere?" appears**
These roulettes may have been deleted on another device while this iPhone hadn't synced for a long time. Choose whether to delete them or restore them from this iPhone. If you choose Later, you'll be asked again, for example the next time you open the app. You can also choose from Roulettes Awaiting Your Choice in Settings > Sync.

**I want to move data to or from the Windows app without sync**
Settings > Export Backup creates a file in the same format as the Windows app's backups. Importing a backup replaces all your current roulettes (history isn't included). To move only items, use CSV from the … menu on the edit screen.

**I'm getting a new iPhone**
If you don't use sync, move your data with iCloud Backup or another iPhone backup. If you use sync, choose the same sync destination on your new iPhone to get the same roulettes (sync settings aren't included in backups, so choose it again).

### Contact

For bug reports and questions, please use [GitHub Issues](https://github.com/SystemAzmax/AppRoulette/issues).

- You need a (free) GitHub account to post.
- Issues are public. Please don't include personal information such as your email address or name.
- For the iPhone app, please start the title with "[iPhone]".
