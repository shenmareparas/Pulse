# Pulse project context

Pulse is a personal AdMob dashboard and widget studio. Each device connects Google accounts independently. There is no hosted application backend.

## Code map

- `android/src/main/java/studio/pulse/` contains the Compose dashboard in Main.kt, editor and previews in Editor.kt and Cards.kt, Google setup in Authorization.kt, reporting and SQLite in Data.kt, aggregation in Model.kt, and Glance widgets and WorkManager in Home.kt.
- `mac/` contains the XcodeGen configuration, SwiftUI application, Swift Charts views, menu bar and WidgetKit extension.
- `windows/` contains the WinUI 3 dashboard, tray integration and floating widgets.
- `desktop/pulse.py` is a local JSON subprocess packaged with PyInstaller. It uses SQLite and the platform credential vault. The desktop apps must remain open to fetch updates.
- `shared/assets/` defines eight templates, configuration choices and sample apps. Expected combined sample earnings today are USD 248.63.

## Current baseline

Android 1.1 uses package studio.pulse and version code 2. It requests admob.readonly. Settings includes Google Cloud setup and displays the installed certificate fingerprint. A different signing key requires its own Android OAuth client registration. Consult README.md for setup and build instructions.

Reports use America/Los_Angeles, a rolling 60-day request window and USD by default. Refresh targets 30 minutes subject to operating system limits.

Six Android unit tests and five desktop helper tests have passed. The Android debug APK has been built. Live Google consent, AdMob reconciliation, device accessibility and desktop compilation remain unverified. The earlier generic consent error obscured the underlying Google status. Confirm client registration and test-user access before diagnosing a new sign-in failure.
