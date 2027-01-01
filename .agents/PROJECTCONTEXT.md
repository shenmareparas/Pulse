# Pulse project context

Pulse is a personal AdMob dashboard and widget studio. Each device connects Google accounts independently. There is no hosted application backend.

## Code map

- `android/src/main/java/studio/pulse/` contains the Compose dashboard in Main.kt, editor and previews in Editor.kt and Cards.kt, Google setup in Authorization.kt, reporting and SQLite in Data.kt, aggregation in Model.kt, and Glance widgets and WorkManager in Home.kt.
- `mac/` contains the XcodeGen configuration, SwiftUI application, Workspace.swift dashboard and Swift Charts views, menu bar and WidgetKit extension.
- `mac/WidgetEditor.swift` hosts the size and appearance preview, template thumbnails and Layout, Style and Data inspector. Shared.swift renders both previews and WidgetKit cards.
- `mac/WidgetComponents.swift` keeps a draft row order and a separate set of enabled components. Main.swift loads the draft on edit or reset and serializes visible rows to Parts. Saved snapshots omit emails and publisher labels. The sidebar uses the in-memory dashboard while custom Reports queries have separate state. UserDefaults.standard stores dashboard preferences. The shared suite holds WidgetKit snapshots.
- `windows/` contains the WinUI 3 dashboard, tray integration and floating widgets.
- `desktop/pulse.py` is a local JSON subprocess packaged with PyInstaller. It uses SQLite and the platform credential vault. The desktop apps must remain open to fetch updates.
- `shared/assets/` defines eight templates, configuration choices and sample apps. Expected combined sample earnings today are USD 248.63.

## Dashboard filters

`mac/Workspace.swift` defines the shared publisher and app menus for Overview, Apps and Reports. Changing publisher clears the app selection. The dashboard uses the network report grouped by ad unit. Custom Reports queries use separate state so switching pages does not replace dashboard data.

## App icons

The layered macOS icon in `mac/Pulse.icon` includes custom dark fills. Preview both appearances in Icon Composer. Android uses adaptive launcher resources with a monochrome layer from API 33. Windows uses `windows/Assets/Pulse.ico` for the executable, windows and tray. Regeneration instructions are in README.md. The macOS release and Android debug builds passed. The Windows icon dimensions and project references were checked on macOS.

## Current baseline

Android 1.1 uses package studio.pulse and version code 2. It requests admob.readonly. Settings includes Google Cloud setup and displays the installed certificate fingerprint. A different signing key requires its own Android OAuth client registration. Consult README.md for setup and build instructions.

Desktop reports use each AdMob publisher’s calendar and fetch 62 days for complete calendar comparisons. Android retains the 60-day Los Angeles window. macOS Today refresh defaults to five minutes. Desktop weekly comparisons end yesterday.

Six Android unit tests and eight desktop helper tests have passed. The Android debug APK has been built. The ad hoc macOS Release build launched on Apple silicon with Xcode 27.3. Overview and Settings were checked on macOS 27.3.1. The bundled helper returned USD 248.63 in sample mode. Two connected accounts were observed. A single app’s previous day and completed seven-day figures were compared with AdMob. Full reconciliation, accessibility, WidgetKit sharing and Windows compilation remain unverified.

The standalone Swift checks cover 384 component cases plus hidden rows, duplicates and JSON round trips. An isolated model and layout check exercised two saved designs, Cancel, Done, Reset and duplication with persistence and networking stubbed. The Layout, Style and Data panels were rendered with synthetic data at large, medium and small sizes respectively. Live editor pointer interaction, filter keyboard focus and launcher theming on a physical Android device remain unverified.

The earlier generic consent error obscured the underlying Google status. Confirm client registration and test-user access before diagnosing a new sign-in failure.
