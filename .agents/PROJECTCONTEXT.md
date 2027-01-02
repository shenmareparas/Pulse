# Pulse project context

Pulse is a personal AdMob dashboard and widget studio. Each device connects Google accounts independently. There is no hosted application backend.

## Code map

- `android/src/main/java/studio/pulse/` contains the Compose dashboard in Main.kt, editor and previews in Editor.kt and Cards.kt, Google setup in Authorization.kt, reporting and SQLite in Data.kt, aggregation in Model.kt, and Glance widgets and WorkManager in Home.kt.
- `mac/` contains the XcodeGen configuration, SwiftUI application, Workspace.swift dashboard and Swift Charts views, menu bar and WidgetKit extension.
- `mac/WidgetEditor.swift` hosts the size and appearance preview, template thumbnails and Layout, Style and Data inspector. Shared.swift renders both previews and WidgetKit cards.
- `mac/WidgetComponents.swift` keeps a draft row order and a separate set of enabled components. Main.swift loads the draft on edit or reset and serializes visible rows to Parts. Saved snapshots omit emails and publisher labels. The sidebar uses the in-memory dashboard while custom Reports queries have separate state. UserDefaults.standard stores dashboard preferences. The shared suite holds WidgetKit snapshots.
- `windows/` contains the WinUI 3 dashboard, MVVM services (`StartupService` for `HKCU\...\Run` auto-start, native Win32 `TrayService` using `Shell_NotifyIconW` with tooltip, notification and **Quit Pulse**, `PreferencesStore` storing `todayRefreshMinutes` and `pinnedWidgets`), shared `WidgetCardControl`, and borderless pinned desktop widget windows (`FloatingWidgetWindow`: pure `WS_POPUP`, `WS_EX_TOOLWINDOW`, `DWMWA_BORDER_COLOR = NONE`, `DesktopAcrylicController` with `IsInputActive = true` for unfocused **Glass** translucency, `GWLP_HWNDPARENT` desktop-shell owner pinning for Show Desktop/gestures, draggable with persisted position/always-on-top/lock). On Windows, widgets inherit `Currency` strictly from Settings, and `Overview`/`Apps`/`Reports`/`Widgets` stretch cleanly across wide windows without `MaxWidth` centering gaps. Closing the main window hides Pulse to the system tray when desktop widgets are pinned. `windows/Pulse.Core/` holds the platform-independent `Report` / `StudioSpec` / `PinnedDesktopWidget` models, `WidgetComponents` stable row ordering logic and `WidgetConfigHelper`. `windows/Pulse.Tests/` contains xUnit tests for the core library.
- `desktop/pulse.py` is a local JSON subprocess packaged with PyInstaller. It uses SQLite and the platform credential vault. The desktop apps must remain open to fetch updates.
- `shared/assets/` defines eight templates, configuration choices and sample apps. Expected combined sample earnings today are USD 248.63.

## Dashboard filters

`mac/Workspace.swift` defines the shared publisher and app menus for Overview, Apps and Reports. Changing publisher clears the app selection. The dashboard uses the network report grouped by ad unit. Custom Reports queries use separate state so switching pages does not replace dashboard data.

## App icons

The layered macOS icon in `mac/Pulse.icon` includes custom dark fills. Preview both appearances in Icon Composer. Android uses adaptive launcher resources with a monochrome layer from API 33. Windows uses `windows/Assets/Pulse.ico` for the executable, windows and tray. Regeneration instructions are in README.md. The macOS release and Android debug builds passed. The Windows icon dimensions and project references were checked on macOS.

## Current baseline

Android 1.1 uses package studio.pulse and version code 2. It requests admob.readonly. Settings includes Google Cloud setup and displays the installed certificate fingerprint. A different signing key requires its own Android OAuth client registration. Consult README.md for setup and build instructions.

Desktop reports use each AdMob publisher’s calendar and fetch 62 days for complete calendar comparisons. Android retains the 60-day Los Angeles window. macOS Today refresh defaults to five minutes. Desktop weekly comparisons end yesterday.

Six Android unit tests and eight desktop helper tests have passed (`desktop/.venv` with `tzdata`, `google-auth-oauthlib`, `keyring` and `pyinstaller`). On Windows, 11 `Pulse.Tests` xUnit tests passed in Debug and Release (`net8.0`), including Settings currency inheritance in `CreateTemplate`. `windows/Pulse.csproj` targets `net8.0-windows10.0.19041.0` with `Microsoft.WindowsAppSDK 1.7.251107005`, `UseWindowsForms=false` (avoiding WPF `MC6000` on `App.xaml`), self-contained publishing via Visual Studio 18 `MSBuild.exe`, and `Pulse.pri` copied to `resources.pri`. The published `Pulse.exe` and `windows/build/Pulse-Windows.zip` were rebuilt and confirmed working on Windows (Settings-only currency inheritance, `Start with Windows`, native system tray icon with **Quit Pulse**, borderless translucent **Glass** acrylic desktop widgets, Show Desktop/gesture persistence, and wide-window scaling). Live AdMob sign-in reconciliation, accessibility, WidgetKit sharing and PyInstaller bundling remain unverified on this machine.

The standalone Swift checks cover 384 component cases plus hidden rows, duplicates and JSON round trips. An isolated model and layout check exercised two saved designs, Cancel, Done, Reset and duplication with persistence and networking stubbed. The Layout, Style and Data panels were rendered with synthetic data at large, medium and small sizes respectively. Live editor pointer interaction, filter keyboard focus and launcher theming on a physical Android device remain unverified.

The earlier generic consent error obscured the underlying Google status. Confirm client registration and test-user access before diagnosing a new sign-in failure.
