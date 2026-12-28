# リリースノート / Release notes

Microsoft Store の「このバージョンの新機能」（listingData の `ReleaseNotes`、1,500 文字まで）に入れる文面を、バージョンごとに残す。新しいバージョンを上に足す。各言語のコードブロックの中身を、そのまま貼り付ける。

## 1.4.2

### 日本語（ja-jp）

```text
【修正】
・「1,000円」のようにカンマのある名前のアイテムが、「テキスト」タブでの編集や CSV の読み込みで、名前が途中で切れたり Weight が変わったりする問題を修正しました。
・Excel で保存し直した CSV ファイルの、引用符で囲まれた名前を正しく読み込めるようにしました。

【すでに名前が変わってしまったアイテムがある方へ】
更新しても元の名前には戻りません。お手数ですが、名前と Weight を入力し直してください。
```

### English (en-us)

```text
Fixes
- Fixed an issue where items with a comma in the name, such as "Tokyo, Japan", could have their name cut off or their weight changed when you edited the Text tab or imported a CSV file.
- Names in quotation marks in CSV files saved again from Excel are now read correctly.

If an item's name has already changed
Updating doesn't restore the original name. Please enter the name and weight again.
```

## 1.4.1

### 日本語（ja-jp）

```text
【修正】
・iPhone 版で先に OneDrive の同期を始めていると、この PC と同期しないことがある問題を修正しました。

【OneDrive で同期している方へ】
更新したあとに「同期の始め方」を聞かれることがあります。この PC と OneDrive の両方のリストを残すときは「合わせる」を選んでください。
```

### English (en-us)

```text
Fixes
- Fixed an issue where this PC might not sync if you had started OneDrive sync on an iPhone first.

If you sync with OneDrive
After updating, you may be asked how to start syncing. To keep the lists on both this PC and OneDrive, choose "Merge".
```

## 1.4.0

### 日本語（ja-jp）

```text
【新機能】
・履歴に、回した端末（この PC、iPhone など）を表示するようになりました。同期しているほかの端末の結果も、どの端末で回したかが分かります。
```

### English (en-us)

```text
New features
- The history now shows the device used for each spin, such as this PC or an iPhone. If you sync, you can also see which device each result came from.
```

## 1.3.0

### 日本語（ja-jp）

```text
【新機能】
・同期先に iCloud Drive を選べるようになりました。「データ」タブの「同期先」で、OneDrive と iCloud Drive を切り替えられます。

【iCloud Drive で同期するには】
iCloud for Windows をインストールし、iCloud Drive をオンにしてください。同期先を切り替えると、新しい同期先で同期し直します。今のリストと履歴は消えません。
```

### English (en-us)

```text
New features
- You can now sync with iCloud Drive. Choose OneDrive or iCloud Drive in "Sync to" on the Data tab.

To sync with iCloud Drive
Install iCloud for Windows and turn on iCloud Drive. When you change where to sync, the app syncs again with the new location. Your lists and history are kept.
```

## 1.2.0

### 日本語（ja-jp）

```text
【新機能】
・回した結果の履歴を、リストごとに見られるようになりました。
・テンプレート（今日のランチ、じゃんけん、サイコロ）からリストを作れるようになりました。
・回すときの効果音と、結果を「リスト名：アイテム名」でコピーするボタンを追加しました。
・英語の表示に対応しました。
・外観（Windows の設定に合わせる・ライト・ダーク）と表示の言語（Windows の設定に合わせる・日本語・English）を「その他」タブで選べるようになりました。

【改善】
・「当たったら除外」で除外中のアイテムの数を表示し、「リセット」でまとめて戻せるようになりました。
・右側のパネルを「操作」「データ」「その他」の 3 つのタブに分け、使いやすくしました。
・最後の 1 つのリストも削除できるようになりました。
・OneDrive 同期を新しくしました。リストと履歴を自動で同期し、ほかの PC で追加・削除したリストも反映します。

【OneDrive 同期をお使いの方へ】
この版から、同期に使う OneDrive のフォルダーが変わりました。古い版の PC とは同期しないため、すべての PC を新しい版に更新してください。
```

### English (en-us)

```text
New features
- See the history of your spins for each list.
- Make lists from templates (Today's Lunch, Rock Paper Scissors, and Dice).
- Added sound effects while spinning, and a button that copies the result as "list name: item name".
- The app is now available in English.
- Choose the appearance (Use Windows setting, Light, or Dark) and the display language (Use Windows setting, 日本語, or English) on the Other tab.

Improvements
- "Remove Winners" now shows how many items are removed, and "Reset" brings them all back.
- The right panel is now organized into three tabs: Edit, Data, and Other.
- You can now delete the last list.
- OneDrive Sync is new. Lists and history sync automatically, including lists added or deleted on your other PCs.

For OneDrive Sync users
Starting with this version, the app syncs through a different folder in OneDrive. PCs with an older version no longer sync with this PC, so please update AppRoulette on all your PCs.
```

## 1.1.0

### 日本語（ja-jp）

```text
・アプリ名を、日本語の環境では「かんたんルーレット」と表示するようにしました。
・「その他」タブに「使い方」ボタンを追加し、使い方ガイドを開けるようにしました。
・アイテムの有効・無効が、読み込み時に元に戻る不具合を直しました。
```

### English (en-us)

```text
- In Japanese-language environments, the app is now displayed as "Kantan Roulette."
- Added a "How to Use" button to the "Other" tab, allowing users to access the usage guide.
- Fixed a bug where the enabled/disabled status of items would reset upon loading.
```

## 1.0.0

最初の公開。/ Initial release.
