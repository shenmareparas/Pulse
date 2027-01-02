<p align="center">
  <img src="shared/assets/icon.svg" alt="Pulse app icon" width="96" height="96">
</p>

<h1 align="center">Pulse</h1>

<p align="center">
  A native, local-first Google AdMob dashboard with customizable home screen and desktop widgets for <strong>Android</strong>, <strong>macOS</strong>, and <strong>Windows</strong>.
</p>

Start exploring immediately with no account required using built-in synthetic data across 8 widget templates (3 sample apps earning a combined USD 248.63 today). No data leaves your device in sample mode.

> **Status:** Early public release built from source. No notarized macOS build, Windows installer, or release-signed Android APK is currently distributed.

## Features

- **Native apps on every platform**
  - **Android** — Kotlin app with resizable launcher widgets and Material/themed adaptive icons.
  - **macOS** — SwiftUI dashboard with WidgetKit widgets and native Liquid Glass controls on macOS 26+.
  - **Windows** — WinUI 3 dashboard with borderless, draggable desktop widgets, translucent Glass acrylic, and system tray support.
- **Customizable widgets** — 8 starter templates (`Overview`, `Minimal`, `Glass`, `Top Apps`, `Analytics`, `Goals`, `OLED`, `Custom`) in Small, Medium, and Large sizes with independent layout, style, and data settings.
- **Local-first & no backend** — Connects directly to the Google AdMob API from each device. Desktop apps communicate with a bundled Python helper over stdin/stdout JSON that exits after each request.
- **OS credential storage** — Stores OAuth credentials in Google Play services (Android), macOS Keychain, or Windows Credential Manager.
- **Accurate reporting** — Deduplicates publisher resources before requesting reports, separates network and mediation data, sums integer micros before formatting, and uses each publisher's reporting time zone on desktop.
- **Privacy mode** — Masks displayed earnings across the dashboard without modifying cached data.

## Quick start (build from source)

### Android

**Requirements:** JDK 17, Android SDK 35 (`ANDROID_HOME` configured), Android 8+.

```sh
cd android
./gradlew assembleDebug testDebugUnitTest
```

Output: `android/build/outputs/apk/debug/Pulse-debug.apk`.

> Android requires a matching signing certificate for in-place updates. Because the private debug keystore is excluded from this repository, a local build normally requires uninstalling any previously installed APK and registering your new SHA-1 signing fingerprint (`./gradlew signingReport`).

**Using Android:**
- Open **Widgets** and choose a design. The preview scrolls independently of the controls below. Reorder visible components with the arrows. **Cancel** discards changes; **Done** saves.
- Add Pulse from your launcher's widget picker and resize it as needed. Tap `↻` to cycle saved designs independently per widget instance, or tap the body to open the configured section.
- To group apps, open **Apps**, select apps under **All publishers**, then choose **My group** in the app filter (one checkbox group is supported). Each widget can separately target a single app or all apps.
- **Reports** accepts ISO dates within the last 60 calendar days. Sample breakdowns use fixed example countries and do not simulate real ad units or mediation.

### macOS

**Requirements:** macOS 14+, Xcode 26+ (for the Liquid Glass SDK), XcodeGen, Python 3.12.

```sh
PYTHON=python3.12 mac/build.sh
```

Output: `mac/build/Pulse-macOS.zip`.

Without `TEAM_ID`, the script uses ad hoc signing. WidgetKit data sharing may require team signing. For a signed build, register the app, widget extension, and shared app group from `mac/project.yml` and the entitlements (updating identifiers consistently if needed), then run:

```sh
TEAM_ID=YOUR_TEAM PYTHON=python3.12 mac/build.sh
```

**Using macOS:**
- **Overview**, **Apps**, and **Reports** share publisher and app filters. Changing publishers resets the app selection; **Clear filters** resets both.
- Use the toolbar to switch periods, mask earnings, or refresh (`⌘R`). Hover over the chart for daily values.
- In **Widgets**, pick a template or **Edit** a saved design. Switch between Small, Medium, and Large, toggle light/dark preview with the sun/moon control, and watch for the clipping warning when content exceeds the selected size.
  - **Layout:** component visibility, ordering (switches keep rows in place; arrows swap adjacent visible items while skipping hidden rows), alignment, spacing, and density.
  - **Style:** backgrounds, colours, typography, and chart appearance (enable Chart, Growth, or Goal in Layout to reveal related options).
  - **Data:** publisher/app filters, periods, number formatting, and widget behaviour (enable Top apps or Goal in Layout to configure them).
- Select **Done** after entering a name, enabling at least one component, and letting the preview finish loading. **Cancel** discards the draft; **Reset template** restores defaults after confirmation.
- Saved widget menus include **Duplicate** and **Export**; use **Import** in the toolbar to load a design.
- In WidgetKit, choose a saved design by its one-based position. Keep Pulse open for network updates; WidgetKit reads the last shared snapshot.

### Windows (x64)

**Requirements:** Windows 10 version 2004+, Visual Studio 18 with the **WinUI application development** workload (`MSBuild.exe` and PRI tasks), .NET SDK, and Python 3.11+ with `tzdata`, `google-auth-oauthlib`, `keyring`, and `pyinstaller` in `desktop/.venv`.

Run the packaging script in PowerShell to build the portable folder and `windows/build/Pulse-Windows.zip`:

```powershell
./windows/build.ps1
```

Or publish a direct self-contained WinUI 3 build with Visual Studio `MSBuild.exe`:

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" windows\Pulse.csproj /t:Publish /p:Configuration=Release /p:RuntimeIdentifier=win-x64 /p:SelfContained=true /p:PublishDir="$PWD\windows\build\publish\" /v:minimal
Copy-Item windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\Pulse.pri windows\build\publish\resources.pri -Force
.\windows\build\publish\Pulse.exe
```

**Using Windows:**
- Windows widgets inherit **Currency** from **Settings**.
- Open **Widgets** → overflow menu → **Pin to desktop** for borderless, draggable widgets with translucent **Glass** acrylic that stay visible during Show Desktop and gestures.
- Right-click a pinned widget to **Refresh**, toggle **Always on top** or **Lock position**, **Edit widget**, **Open dashboard**, or **Remove from desktop**.
- Pinned widgets and their positions are saved in `preferences.json` and restored on launch. Enable **Settings → Start with Windows** to launch at sign-in.
- Closing the main window while widgets are pinned hides Pulse to the system tray (right-click the tray icon to open, refresh, or **Quit Pulse**).

## Google Cloud & AdMob setup

To view live data, enable the [AdMob API](https://console.cloud.google.com/apis/library/admob.googleapis.com) in your own Google Cloud project, configure the Google Auth Platform, and add your Google account(s) as test users while in testing mode. An existing AdMob publisher account is required. Sign in separately on each device.

- **Android** (requests `admob.readonly` only):
  - Open **Settings → One-time Google Cloud setup → Show instructions**.
  - Choose **External** for a personal Google account, add sign-in emails under **Audience → Test users**, and add `https://www.googleapis.com/auth/admob.readonly` under **Data Access**.
  - Under **Clients**, create an **Android** OAuth client for package `studio.pulse` with your signing certificate's SHA-1 fingerprint (`./gradlew signingReport` for local builds).
  - Connect via **Settings → Connect Google account** on a device with Google Play services.
- **macOS & Windows** (requests `admob.readonly`, `admob.report`, `openid`, and `userinfo.email`):
  - Create a **Desktop app** OAuth client in Google Cloud and download its JSON file (an Android OAuth client will not work for desktop sign-in).
  - Save it to `~/.pulse/client.json` (macOS) or `%USERPROFILE%\.pulse\client.json` (Windows), or use **Settings → Import OAuth JSON** (macOS) / **Settings → Google Cloud setup → Import OAuth JSON…** (Windows).
  - Keep `client.json` private and never commit it to Git.
  - Connect via **Settings → Connect Google account** / **Connect account**. Sign-in opens your default browser with a temporary loopback callback.
  - Removing an account in Pulse is local only. Revoke access in your Google Account permissions to withdraw consent.

> **Privacy note:** Reports, widget snapshots, app names, verified account emails (stored locally in SQLite on desktop), and preferences are stored locally and **unencrypted**. Privacy mode only masks displayed values. Exported widget JSON contains configuration fields, filter identifiers, and design names — do not put secrets in design names.

## Reporting rules & shared contract

- **Deduplication & caching:** Requests are deduplicated by the AdMob API publisher resource name. Network and mediation reports stay separate. Caches are keyed by connected account set, currency, source, and breakdown. Incomplete or warning-bearing responses are rejected, and failed refreshes preserve previously cached data.
- **Math & time zones:** Integer micros are summed before formatting; CTR, match rate, show rate, and eCPM are recomputed from combined counts (missing denominators show `—`). The selected currency is requested directly from AdMob. Desktop uses each publisher's reporting time zone; Android and sample data use `America/Los_Angeles`.
- **Periods:** On desktop, 7-day and 30-day periods end yesterday. Overview activity and ad unit panels compare the last 7 complete publisher days against the preceding 7. Today and Month (`month to date`) include the partial current day and compare against the immediately preceding equal-length interval. Goals use the day or month ending at the selected end date.
- **Shared widget schema:** `shared/assets/studio.json` defines strings, option lists, and template defaults across all platforms. `Parts` is an ordered comma-separated subset of enabled components; `Family` is `Small`, `Medium`, or `Large`. Sample rows live in `shared/assets/sample.json`.
- **Background refresh:** Android uses WorkManager with the shortest configured refresh preference. On macOS, Today checks every 5 minutes by default while open (configurable to 1, 5, 10, 15, or 30 minutes in Settings), with a separate interval for other periods. OS scheduling and API limits may delay updates.

## App icons

Pulse uses a blue and teal pulse mark:
- **Android:** Adaptive launcher icon with monochrome themed icon support on Android 13+ (`android/src/main/res/drawable`).
- **macOS:** Layered Icon Composer asset (`mac/Pulse.icon`).
- **Windows:** Multi-size executable, window, and tray icon (`windows/Assets/Pulse.ico`).

After updating the SVG paths, regenerate the Windows icon from the repository root:

```sh
uv run --with resvg-py==0.6.0 windows/Assets/build_icon.py
```

Keep the Android vector drawables in `android/src/main/res/drawable` in sync with the artwork.

## Tests & verification

All automated tests run offline using synthetic data and mocked HTTP responses:

```sh
# Desktop Python helper (use desktop\.venv\Scripts\python.exe on Windows)
python3 -m unittest discover -s desktop

# Android unit tests and debug build
cd android && ./gradlew testDebugUnitTest assembleDebug

# Windows C# core logic tests
dotnet test windows/Pulse.Tests/Pulse.Tests.csproj

# macOS widget component regression checks
mkdir -p mac/build
swiftc mac/WidgetComponents.swift mac/Tests/ComponentChecks.swift -o mac/build/component-checks
mac/build/component-checks
```

## Limitations & known gaps

- The widget editor is a structured approximation; actual OS widgets may clip or omit lower components at smaller sizes.
- Typography, gradients, glass effects, chart labels, colours, and density vary slightly across Android, macOS, and Windows.
- Desktop widgets require the main Pulse process to fetch fresh data.
- Multiple named app groups, arbitrary custom colour pickers, desktop custom date ranges, store submission artwork, notarized macOS packages, Windows installers, and release-signed Android builds are not yet included.
- Before relying on revenue totals, compare a closed date in the AdMob console against Pulse using matching time zone, source, currency, publisher, and app. Full cross-device, live-account, and screen-reader (TalkBack, VoiceOver, Narrator) verification matrices remain ongoing.

## License

Released under the [MIT License](LICENSE).
