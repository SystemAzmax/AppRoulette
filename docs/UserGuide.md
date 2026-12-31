# AppRoulette User Guide

English | [日本語](UserGuide_ja.md)

AppRoulette spins a roulette wheel to pick one item from the items you register.
You can make some items more likely to be picked (weights), and leave picked items out of later draws.
The results of your spins are kept in a history.

There is also a [web version](https://roulette.systemazmax.com/en/) that you can use in your browser without installing anything. With OneDrive sync, you can use the same lists there too.

The app is shown in Japanese when the Windows display language is Japanese, and in English otherwise. This guide uses the English labels.
Windows shows the app as "AppRoulette" when the display language is not Japanese, and as "かんたんルーレット" when it is Japanese.

- [1. Getting Started](#1-getting-started)
- [2. Screens and Features](#2-screens-and-features)
- [3. Troubleshooting](#3-troubleshooting)
- [4. Uninstalling](#4-uninstalling)
- [Contact](#contact)

## 1. Getting Started

### Start the App

Start "AppRoulette" from the Start menu.
The first time you start the app, there are three lists: "Today's Lunch", "Rock Paper Scissors", and "Dice (1-6)".
If you updated from an earlier version, your lists stay as they were.

The window has three areas, from left to right.

| Area | Contents |
| --- | --- |
| Left | The roulette wheel |
| Center | The items of the selected list (the "Details" and "Text" tabs), the history (the "History" tab), and the **Spin** button |
| Right | Selecting and managing lists, item operations, and the "Edit", "Data", and "Other" tabs |

### Spin the Wheel for the First Time

1. Select **Add List** on the right to make a new list.
2. Select the "Text" tab in the center, and type the things to choose from, one per line. You can also copy and paste them from another app.

   ```
   Curry
   Ramen
   Sushi
   ```

3. Select **Spin**. The wheel spins, and when it stops, the picked item appears in "🎉 Result".
4. Select **OK** to close it. Select **Copy** to copy one line, "list name: item name", to the clipboard.

You can also select one of the lists that are there from the start, such as "Today's Lunch", and spin it right away.

Your changes are saved automatically. There is no save command.

## 2. Screens and Features

### Spin the Wheel

Use any of the following. You can't spin again while the wheel is spinning.

- Select the **Spin** button
- Click inside the wheel
- Press Space or Enter while the **Spin** button is selected (it is selected when the app starts and after each spin)

While another button or check box is selected, Space and Enter work on that button or check box.

Unchecked items don't appear on the wheel and are left out of the draw.
While the wheel is spinning, you can't edit the items or lists. You can edit them again when it stops.

While the wheel spins, a "click" sounds each time it passes a border between items, and a "ding" sounds when it stops. You can turn the sounds on or off with "Sound Effects" on the "Other" tab.

When the wheel stops, "🎉 Result" appears. Select **Copy** to copy one line, "list name: item name" (for example, "Today's Lunch: Curry"), to the clipboard. **OK** is selected at first, so you can close the result with Space or Enter.

### Register Items (the "Details" Tab)

Edit the items in a table. Each list can have up to 30 items.
The number of items appears to the right of the tabs, such as "5/30".

| Item | Description |
| --- | --- |
| On | Uncheck an item to leave it out of the draw for now. When two or fewer items are on, you can't uncheck any more |
| Name | The name shown on the wheel. Items with an empty name are not saved |
| Weight | A number from 1 to 5. Larger values make the item more likely to be picked (the default is 1). An item with a weight of 2 is twice as likely to be picked as an item with a weight of 1 |

Below the table, "Up to 30 items" appears when the list has 30 items, and "Duplicates: ..." appears when items have the same name.
Items with the same name still work, but you can't tell them apart on the wheel.

### Register Items (the "Text" Tab)

Type one item per line as "name,weight". If you omit the weight, it is 1.

```
Curry,3
Ramen
Sushi,2
```

- A weight outside 1 to 5 is changed to 1 or 5.
- Lines after the 30th are not read.
- When you edit the text, each item keeps the "On" check of the item with the same name.

### See the History (the "History" Tab)

Shows the results of your spins for the selected list, newest first. Dates and times are shown in this PC's time.

- Up to 100 recent results are kept across all lists.
- Select **Clear History** to clear the history of all lists after you confirm. You can't undo this.
- When you delete a list, its history is also deleted.
- If you sync, results spun on your other PCs also appear.

### Items

The buttons under "Items" on the "Edit" tab on the right work on the table on the "Details" tab.

| Button | Description |
| --- | --- |
| Add Item | Adds "New Item" to the end of the table |
| Delete Selected | Deletes the item selected in the table |
| Move Up / Move Down | Moves the selected item up or down by one |
| Sort | Sorts the items by name |
| Shuffle | Puts the items in random order |

### Use Several Lists

Select the list to use in the "List" combo box at the top right. The position of the list appears to its right.
The items and the "Remove Winners" setting are saved for each list.
The following are on the "Edit" tab below the combo box and the save status (**Clear** and the save status are to the right of and below the combo box).

| Item | Description |
| --- | --- |
| Clear | Deletes all items in the selected list after you confirm. You can't undo this |
| (Save status) | Shows "Saving", "Saved", and so on. If it shows "Save failed", see [Troubleshooting](#couldnt-save-appears) |
| Remove Winners | When on, the picked item is automatically left out of later draws (its "On" check is cleared). When only one item is left on, no more items are removed |
| "Removed: 2 / 6" and **Reset** | When "Remove Winners" is on or some items are removed, shows the number of removed items and the number of all items. Select **Reset** to turn all removed items back on after you confirm |
| The list name box and **Rename** | Type a name for the list and select **Rename** below the box to save it. Until you do, "Not saved" appears |
| Reset (next to Rename) | Sets the name box to "New List". To save it, select **Rename** |
| Add List | Adds a new empty list named "New List" |
| Delete List | Deletes the selected list after you confirm. Its history is also deleted. You can't undo this |
| Duplicate List | Copies the selected list, including its items |
| From Template | Adds a list with items, chosen from "Today's Lunch", "Rock Paper Scissors", and "Dice (1-6)" |
| Move List Up / Move List Down | Changes the order of the lists |

You can delete the last list too. When there are no lists, "No Lists" appears. Make a list with **Add List** or **From Template**.

### Data: CSV, Backup, and Sync

These are on the "Data" tab on the right.

**CSV (Selected List)**

| Button | Description |
| --- | --- |
| Export CSV | Saves the items of the selected list to a CSV file. The first line is the header, "Item,Weight" ("アイテム名,Weight" when the app is shown in Japanese), and you can open the file in Excel and other apps |
| Import CSV | Reads a CSV file and replaces the items of the selected list. If the list has items, you confirm before they are replaced |

In a CSV file, write one item per line as "name,weight". The header line ("Item,Weight" or "アイテム名,Weight") is optional.
Files in UTF-8, UTF-16, and Shift_JIS can be read. The file can be up to 5 MB.

**Backup (All Lists)**

| Button | Description |
| --- | --- |
| Save Backup | Saves all lists and items to one file. The history isn't included |
| Restore Backup | Restores all lists and items from a backup file. Your current data is replaced and the history is cleared (you confirm first; you can't undo this). If you sync, the lists on your other PCs are replaced too |

The backup file that you restore can be up to 50 MB.
Before you replace your PC or reinstall the app, save a backup file with **Save Backup**.

**Sync**

This syncs your lists and history with your other PCs that use the same OneDrive or iCloud Drive, through your OneDrive or iCloud Drive folder.
Choose which one to use in **Sync to**. It is OneDrive at first.

| Sync to | What you need |
| --- | --- |
| OneDrive | Sign in to the OneDrive app in Windows. If you already use it on the PC, no setup is needed |
| iCloud Drive | First, turn on iCloud Drive sync in AppRoulette on your iPhone or iPad. Then install iCloud for Windows on the PC and turn on iCloud Drive |

When you change where to sync, the app starts syncing from the beginning with the new place (see "When you sync for the first time" below). Changing it doesn't delete the lists and history on this PC, and the files in the previous place are kept.

- The app syncs automatically when it starts, when its window comes to the front, and every minute while the window is in front. It also syncs shortly after you change a list or spin the wheel.
- Select **Sync Now** to sync right away.
- Lists (name, items, weights, whether each item is on, the "Remove Winners" setting, and the order) and the history of spin results are synced. Lists added or deleted on another PC are also reflected.
- If the same list is changed on two PCs, the later change is used.
- Settings such as sound effects, appearance, and display language are not synced.
- The status shows "Waiting to sync", "Syncing", "Synced", or "Sync failed". If the place to sync isn't found, the reason is shown.

Changes made on another PC are reflected in the next sync after the OneDrive app or iCloud for Windows brings them to this PC. To reflect them right away, select **Sync Now**.

**When you sync for the first time**

If both this PC and the place you sync to have lists, you choose how to start syncing.

| Choice | Description |
| --- | --- |
| Merge | Keeps the lists of both |
| Use Sync Folder's Data | Replaces this PC's lists and history with the ones in the sync folder (can't be undone) |
| Use This PC's Data | Deletes the lists in the sync folder on all your PCs and uses this PC's lists (can't be undone) |

If you select **Later**, the app doesn't sync until you select **Sync Now**.

**Lists that may have been deleted on another PC**

On a PC that hasn't synced for a long time (more than 90 days), lists deleted on another PC may remain only on this PC. In that case, you choose what to do with them.

| Choice | Description |
| --- | --- |
| Delete All | Deletes them from this PC too (can't be undone) |
| Restore All | Restores them to all your PCs |
| Choose One by One | Chooses **Restore** or **Delete** for each list |

If you select **Later**, you can keep using them on this PC. You are asked again when the app starts, when its window comes to the front, or when you select **Sync Now**.

**After updating from an older version**

Starting with version 1.2.0, the app syncs through a different folder in OneDrive (`Apps\AppRoulette\sync`). PCs with an older version of AppRoulette no longer sync with this PC, so please update AppRoulette on all your PCs. The old folder (`Apps\AppRoulette\groups`) isn't used. After updating all your PCs, you can delete it.

### Other

These are on the "Other" tab on the right. Your settings are kept the next time you start the app.

| Item | Description |
| --- | --- |
| Reset Window Size | Returns the window to its initial size for your screen |
| Always on Top | When on, keeps the window in front of other windows |
| Sound Effects (Spinning) | Turns the "click" and "ding" sounds on or off while spinning. It is on at first |
| Theme (Appearance) | Chooses the colors of the app from "Use Windows setting", "Light", and "Dark". The change takes effect right away. It is "Use Windows setting" at first |
| Display language (Language) | Chooses the language of the app from "Use Windows setting", "日本語" (Japanese), and "English". The change takes effect after you restart the app. Select **Restart now**, which appears when you change it, to restart right away |

When "Display language" is "Use Windows setting", the app is shown in Japanese if Windows is set to Japanese, and in English otherwise. You can't restart while the wheel is spinning. If you're typing a list name that hasn't been saved, the app asks before restarting.

The window opens with the same size and position the next time you start the app.

### App Info

These are on the "Other" tab.

| Item | Description |
| --- | --- |
| About this app | Shows the app version and other details |
| License information | Shows the licenses of the software the app uses |
| User guide | Opens this page (the user guide) in your web browser |
| Release notes | Shows what changed in each version in your web browser |
| More apps | Shows other apps by this app's developer in your web browser |
| Rate this app | Opens the ratings and reviews page in the Microsoft Store |

## 3. Troubleshooting

### I can't select Spin

You can't select it while the wheel is spinning, or when no items are on.
Register items, or check "On" on the "Details" tab.

### I can't uncheck an item

When two or fewer items are on, you can't uncheck them.
Turn on other items or add more items.

### I want to bring back items removed by "Remove Winners"

On the "Details" tab, check "On" for that item again.
To bring back all of them, select **Reset** next to "Removed: 2 / 6".

### No sound plays

- Check that "Sound Effects" on the "Other" tab is on.
- Check the Windows volume, and that the sound isn't muted.

### I want to register more than 30 items

Each list can have up to 30 items. Split them into several lists.

### "Couldn't Save" appears

A red bar appears at the top of the window and shows what couldn't be saved.
Restart the app and try again.
If it keeps happening, open the log with **Open Log** on the bar, and let us know through [Contact](#contact) with its contents.

### "OneDrive was not found on this PC" appears

Sign in to the OneDrive app in Windows, and then restart AppRoulette.

### "iCloud Drive was not found on this PC" appears

Install iCloud for Windows on the PC, sign in, and turn on iCloud Drive. Then select **Sync Now**.

### "AppRoulette's folder isn't in iCloud Drive yet" appears

AppRoulette on your iPhone or iPad creates the folder in iCloud Drive.
Turn on iCloud Drive sync on your iPhone or iPad first. After the folder reaches this PC, select **Sync Now**.

### My lists don't sync to my other PC

- Check that the same place is selected in **Sync to** on all your PCs.
- Check that the OneDrive app or iCloud for Windows has finished syncing, using its icon on the taskbar. If you are offline, changes are synced after you connect.
- After the files are synced, select **Sync Now** in AppRoulette.
- PCs with an older version of AppRoulette don't sync with this PC. Update AppRoulette on all your PCs.
- If "Sync failed" appears, wait a moment and select **Sync Now** again.
- If a message asks you to update the app to sync, update AppRoulette in the Microsoft Store.

### I want to move my data to another PC

1. On the old PC, save a file with **Save Backup** on the "Data" tab.
2. Copy the file to the new PC.
3. On the new PC, select the file with **Restore Backup**.

## 4. Uninstalling

In the Start menu, right-click "AppRoulette" and choose "Uninstall".

- Uninstalling deletes the lists and items, history, settings, and error logs saved on your PC.
- Files in your OneDrive folder (`Apps\AppRoulette`; the name of `Apps` may differ depending on your language) are not deleted. If you don't need them, delete them in File Explorer. Don't delete them if you keep syncing on your other PCs.
- Files in iCloud Drive (the "AppRoulette" folder in iCloud Drive) are not deleted either. AppRoulette on your iPhone or iPad uses the same folder, so don't delete it if you keep syncing.
- CSV files and backup files that you saved are not deleted.

## Contact

To report a bug or make a request, please use [GitHub Issues](https://github.com/SystemAzmax/AppRoulette/issues).
For privacy, see the [Privacy Policy](PrivacyPolicy.md).
