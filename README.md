# AppRoulette

English | [日本語](README_ja.md)

A Windows desktop app that spins a roulette wheel to pick one item from the items you register. Its Japanese name is かんたんルーレット, which Windows shows when the display language is Japanese. The screens are shown in Japanese when the display language is Japanese, and in English otherwise. Built with WinUI 3 and .NET 10, it is distributed through the Microsoft Store.

## Features

- **Multiple Lists**: Starts with 3 template lists (Today's Lunch, Rock Paper Scissors, and Dice (1-6)); you can add, delete, duplicate, reorder, and rename lists, and make lists from templates
- **Item Editing**: Register up to 30 items per list. Edit them in a table on the "Details" tab, or type or paste one item per line on the "Text" tab
- **Weights**: Give each item a weight from 1 to 5; items with larger weights are more likely to be picked
- **Excluding Items**: Unchecked items are left out of the draw. With "Remove Winners" turned on, the picked item is left out automatically. "Removed: 2 / 6" shows how many items are left out, and "Reset" brings them all back
- **Animated Roulette Wheel**: A wheel that slows down before it stops, drawn with Win2D. Sound effects play as it passes each border and when it stops (they can be turned off)
- **Copying the Result**: Copy the result to the clipboard as one line, "list name: item name"
- **History**: See the results of your spins for each list, newest first (up to 100 across all lists)
- **Automatic Saving**: Changes are saved automatically to a SQLite database
- **CSV Import and Export**: Read and write the items of the selected list as a CSV file
- **Backup and Restore**: Save all lists and items to one file, and restore them from it
- **Sync**: Sync lists and history with your other PCs automatically through the OneDrive or iCloud Drive folder (to use iCloud Drive, turn on sync in the iPhone and iPad version first)
- **Window**: Opens with the previous size and position, and can stay on top of other windows
- **Appearance and Display Language**: Choose the theme (Use Windows setting, Light, or Dark) and the display language (Use Windows setting, 日本語, or English)
- **Error Notifications**: Save failures and unexpected errors are shown at the top of the window and recorded in a log file

## Technology Stack

- **Framework**: .NET 10
- **UI Framework**: WinUI 3 (Windows App SDK)
- **Rendering**: Win2D
- **Data Persistence**: SQLite (Microsoft.Data.Sqlite)
- **Architecture**: MVVM (Model-View-ViewModel)
- **Community Toolkit**: MVVM Toolkit for property binding and commands
- **Testing**: xUnit
- **Distribution**: MSIX package (Microsoft Store)

## Project Structure

```
AppRoulette.slnx                  # Solution
AppRoulette/
├── AppRoulette/                  # The app (WinUI 3)
│   ├── Program.cs                # Entry point (only one instance runs at a time)
│   ├── App.xaml(.cs)             # Startup and handling of unexpected exceptions
│   ├── MainWindow.xaml(.cs)      # Main window
│   ├── Services/                 # Dialogs, window position and size, app information
│   ├── Views/                    # Roulette wheel rendering (Win2D), panel for laying out buttons
│   └── ThirdPartyNotices.txt     # Licenses of the software the app uses
├── AppRoulette.Core/             # Code that does not depend on WinUI
│   ├── Models/                   # Lists, items, and data for backup
│   ├── Services/                 # SQLite storage, backup, CSV, logging
│   ├── Sync/                     # Sync (file format, reading and writing, merging)
│   └── ViewModels/               # Screen state and logic, spin animation calculations
├── AppRoulette.Tests/            # Unit tests
└── AppRoulette (Package)/        # MSIX package for the Store (manifest, package images, and display names per language)
docs/                             # Developer documents (build guide, how OneDrive sync works)
tools/                            # Scripts that create the icon, package images, and license notices
```

## Key Components

### Models (AppRoulette.Core)
- **RouletteGroup**: A list, with a display name, up to 30 items, and the exclude-on-win setting
- **RouletteItem**: An item, with a name, a weight, and whether it is enabled

### ViewModels (AppRoulette.Core)
- **MainViewModel**: Manages lists and items, and handles drawing, saving, syncing, and error notifications (syncing is in `MainViewModel.Sync.cs` and `MainViewModel.SyncPrompts.cs`)
- **HistoryViewModel**: Records, shows, and clears the history
- **SpinAnimationViewModel**: Holds the spin animation state and calculates where the wheel stops

### Services (AppRoulette.Core)
- **SqliteGroupRepository / SqliteItemRepository / SqliteHistoryRepository / SqliteAppSettingsRepository**: Read and write SQLite
- **RouletteTemplates**: Loads the templates (`Resources/templates.json`)
- **WheelBoundaries / TickThrottle**: Count the borders for sound effects and thin out the clicks
- **AppAppearance**: Theme and display language values, and how the display language is decided
- **DatabaseInitializer**: Creates the database and its tables
- **OneDriveSyncLocation / ICloudDriveSyncLocation / SyncFolder / SyncFormat / SyncMerge / SyncDeviceStateStore**: Sync through the OneDrive or iCloud Drive folder (`Sync/`)
- **BackupSerializer / SqliteBackupRepository**: Create and restore backups
- **CsvFileEncoding**: Detects and converts the text encoding of CSV files
- **ApplicationLogger / ErrorLogFile**: Error log
- **RandomService**: Random numbers for the draw

### Views (AppRoulette)
- **MainWindow**: Main window
- **RouletteRenderer**: Draws the roulette wheel with Win2D
- **UniformWrapPanel**: Lays out the buttons under "App Info" at the same width
- **ContentDialogService**: Confirmation, message, and choice dialogs
- **SoundEffectPlayer**: Plays the sound effects (`Sounds/*.wav`)
- **AppAppearanceApplier**: Applies the theme and display language to the app, and restarts the app
- **WindowPositionService / WindowSizeCalculator**: Save and calculate the window position and size

## Getting Started

### Prerequisites
- Windows 10 version 1809 or later, or Windows 11
- .NET 10 SDK
- Visual Studio 2026 or later (Community Edition supported)

### Building and Running

1. Clone the repository:
   ```bash
   git clone https://github.com/SystemAzmax/AppRoulette.git
   ```

2. Open `AppRoulette.slnx` in Visual Studio

3. Set **AppRoulette (Package)** as the startup project and press F5

- The build output of the `AppRoulette` project (`bin\...\AppRoulette.exe`) is meant for the package, so it crashes if you start it directly.
- To create a package for the Store, see the [build guide](docs/BuildGuide.md) (in Japanese).

## Usage

1. **Choose a list**: Select the list to use in the combo box at the top right
2. **Register items**: Add items with **アイテム追加** (Add Item) on the "詳細" tab, then enter the name and weight. On the "テキスト" tab, type or paste one item per line as "name,weight" (the weight is 1 if omitted)
3. **Spin the wheel**: Press **スタート** (Start), click the wheel, or press Space or Enter while the button is selected
4. **Exclude picked items**: To leave picked items out of later draws, turn on **当たったら除外**
5. **Saving**: Changes are saved automatically

For details on each part of the screen and troubleshooting, see the [User Guide](docs/UserGuide.md).

## Architecture Details

### MVVM Pattern
- **Model**: `RouletteGroup` and `RouletteItem` represent the data
- **View**: `MainWindow.xaml` defines the screen and binds to the ViewModel with `x:Bind`
- **ViewModel**: `MainViewModel` holds the screen state and logic

### Project Separation
- Code that does not depend on WinUI (ViewModels, storage, sync, and so on) is in `AppRoulette.Core` and is tested by `AppRoulette.Tests`
- Code that depends on the UI or Windows features (dialogs, the window, rendering) is in `AppRoulette`

### Passing Services
- `MainWindow` creates the services and passes them to the `MainViewModel` constructor (no DI container is used)
- Services are received through interfaces, so tests replace them with fakes (`AppRoulette.Tests/Fakes`)

## Code Standards

See [.github/copilot-instructions.md](.github/copilot-instructions.md) (in Japanese) for details.

- **Comments**: XML documentation comments for all methods
- **Naming**: PascalCase for classes/methods, camelCase for variables
- **Constants**: UPPER_SNAKE_CASE for constant values
- **Private Fields**: Prefixed with underscore (`_fieldName`)
- **Formatting**: 80-character line limit, space-based indentation

## Testing

The project includes unit tests in the `AppRoulette.Tests` project. Run tests with:

```bash
dotnet test AppRoulette/AppRoulette.Tests/AppRoulette.Tests.csproj -c Release -p:Platform=x64
```

GitHub Actions (`.github/workflows/build.yml`) also runs the tests, for example on pushes to the `main` and `product*` branches.

## Data and Files

### Storage Locations

| | Location |
| --- | --- |
| Data (SQLite) | `%LOCALAPPDATA%\Packages\<package name>\LocalCache\Local\AppRoulette\roulette.db` |
| Error log | `%LOCALAPPDATA%\Packages\<package name>\LocalState\logs\error.log` |
| OneDrive sync | `%OneDrive%\Apps\AppRoulette\sync\` (the name of `Apps` may differ depending on the language; `roulettes\<list ID>.json`, `history\<device ID>.json`, and so on) |
| iCloud Drive sync | `%USERPROFILE%\iCloudDrive\iCloud~com~systemazmax~AppRoulette\sync\` (shown as "AppRoulette" in File Explorer; the files are the same as for OneDrive sync) |

On a PC that used the earlier exe version (the version without a package), the data stays in `%LOCALAPPDATA%\AppRoulette\roulette.db` (see the [build guide](docs/BuildGuide.md), in Japanese).

### File Formats
- **CSV**: The first line is a header (`Item,Weight` or `アイテム名,Weight`, depending on the display language; either can be read), followed by one item per line. Files are written in UTF-8 with a BOM; UTF-8, UTF-16, and Shift_JIS files can be read
- **Backup**: A JSON file that contains all lists and items
- **Sync**: One JSON file per list and one history file per device (see [how OneDrive folder sync works](docs/OneDriveSyncSetup.md), in Japanese). The `groups\` folder of older versions is neither read nor written

### Icons
- Executable and window icon: `AppRoulette/AppRoulette/Copilot_20260614_202528.ico` (ICO with sizes from 16 to 256 px)
- Store package images: `AppRoulette/AppRoulette (Package)/Images/`
- Source image: `docs/Copilot_20260614_202528.png` (see the [build guide](docs/BuildGuide.md) for how to recreate the icons)

## Performance Considerations

- **Roulette Animation**: Drawn at about 60 fps (every 16 ms)
- **Automatic Saving**: Changes made in quick succession are saved together in one write
- **Distribution Size**: Only the Windows App SDK components the app uses are referenced, so DLLs for unused features are not included

## Security Considerations

- **Network**: The app does not communicate over the network. Sync only reads and writes files in the OneDrive or iCloud Drive folder on the PC; the OneDrive client or iCloud for Windows syncs them with the cloud
- **Data Location**: Data is stored in a per-user folder (`%LOCALAPPDATA%`)
- **Database**: Values entered by the user are passed to SQLite through parameterized queries

## Contributing

Contributions are welcome! Please follow the coding standards in [.github/copilot-instructions.md](.github/copilot-instructions.md).

## License

© 2026 SystemAzmax

This repository has no open source license. The source code is publicly available, but SystemAzmax retains the copyright.

For the licenses of the software the app uses, see `AppRoulette/AppRoulette/ThirdPartyNotices.txt` (also opened by the "ライセンス情報" (License Information) button in the app).

## Support

For issues, questions, or suggestions, please visit the [GitHub Issues](https://github.com/SystemAzmax/AppRoulette/issues) page.

## Roadmap

- [x] Multi-language support (i18n)
- [ ] Custom color themes for lists
- [x] Import/Export functionality (CSV, backup)
- [ ] Animation customization options
- [x] Sound effects during spin

---

Built with ❤️ using .NET 10 and WinUI 3
