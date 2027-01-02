# Pulse

Pulse is a personal AdMob dashboard. Start without an account to explore the eight templates with synthetic reports. The three sample apps earn a combined USD 248.63 today. No data leaves the device in sample mode for reporting.

## Android

Install the debug APK on Android 8 or later. To build from source, install JDK 17 and Android SDK 35 and set ANDROID_HOME. Run the following from the android directory.

```sh
./gradlew assembleDebug testDebugUnitTest
```

The output is `build/outputs/apk/debug/Pulse-debug.apk`. Android requires a matching signing certificate for updates. The private debug signing key is intentionally excluded. A local build will normally require uninstalling this APK and registering a new signing fingerprint.

1. Open Widgets and select a design. The upper preview scrolls independently of the controls below. Reorder visible components with the arrows. Cancel discards the draft. Done saves it.
2. Add Pulse through your launcher's widget picker. Resize it using the launcher. Use ↻ to cycle saved designs independently for each instance. Tap the body to open the configured section.
3. To group apps, open Apps, check apps under All publishers, then choose My group in the app filter. This build supports one checkbox group. Each widget can separately select a single app or all apps.
4. Reports accepts ISO dates within the last 60 calendar days. Sample breakdowns use fixed example countries. They do not simulate real ad units or mediation.

## App icons

Pulse uses a blue and teal pulse mark. Android 8 and later use the adaptive launcher icon. On Android 13 or later, enable themed icons in a compatible launcher to use its colour palette. macOS uses the layered Icon Composer asset in `mac/Pulse.icon`. The sidebar displays the system app icon. Windows uses `windows/Assets/Pulse.ico` for the executable, windows and notification area.

After editing the SVG paths, run `uv run --with resvg-py==0.6.0 windows/Assets/build_icon.py` from the repository root to regenerate the Windows icon. Keep the Android vectors in `android/src/main/res/drawable` in sync with the artwork.

## Google access

Enable the [AdMob API](https://console.cloud.google.com/apis/library/admob.googleapis.com) in your own Google Cloud project. Configure Google Auth Platform and add your own Google users as test users when appropriate. Android requests only admob.readonly. The desktop helper requests admob.readonly, admob.report, openid and userinfo.email. Pulse stores the verified email locally in SQLite. On macOS, Settings shows it when privacy mode is off. For an older connection, select Reconnect to show email and choose the same Google account. This replaces that connection and clears cached reports after sign-in. Consent, API availability, Google account permissions, and an existing AdMob publisher are required. Sign in separately on each device.

* For Android open Settings → One-time Google Cloud setup → Show instructions. The shortcuts open Google Cloud in your browser. Choose External for a personal Google account, add each sign-in email under Audience → Test users while testing, and add https://www.googleapis.com/auth/admob.readonly under Data Access. In Clients create an Android OAuth client for `studio.pulse`. The supplied debug APK uses SHA-1 `BE:F9:62:B2:AF:57:70:74:59:93:52:C9:09:4F:BE:E4:4C:EF:7F:BF`. For a local build use `./gradlew signingReport`. Google Play services holds credentials. Use Settings → Connect Google account on a device with Google Play services.
* For desktop download a **Desktop app** OAuth client JSON file to `~/.pulse/client.json` on macOS or `%USERPROFILE%\.pulse\client.json` on Windows. On macOS use Settings → Import OAuth JSON to save the downloaded file in that location, then choose Connect Google account. An Android OAuth client will not work for desktop sign-in. Keep the JSON private. Settings opens the system browser with a temporary loopback callback. The packaged Python helper uses Google's OAuth library and stores credentials in macOS Keychain or Windows Credential Manager. Account removal is local. Revoke the app in Google Account permissions to withdraw consent.

Reports, widget snapshots, app names, and preferences are local and unencrypted. Privacy mode masks displayed values. It does not encrypt data. Exported widget JSON includes filter identifiers and design names. The app exports configuration fields only. Never enter secrets in design names.

## Desktop build recipes

Each native UI starts a local subprocess for AdMob, SQLite and OAuth. The helper uses stdin and stdout for JSON and exits after each request. No hosted service is required.

* Pulse runs on macOS 14 or later. Build with Xcode 26 or later for the Liquid Glass SDK, XcodeGen and Python 3.12. For local use run `PYTHON=python3.12 mac/build.sh` from the repository root. Without TEAM_ID the build uses ad hoc signing. Widget data sharing may require team signing. For a team build, register the app, extension and shared app group from mac/project.yml and the entitlements, changing the identifiers consistently if necessary. Run `TEAM_ID=YOUR_TEAM PYTHON=python3.12 mac/build.sh`. The script targets mac/build/Pulse-macOS.zip. Use the toolbar to switch periods, mask earnings or refresh (⌘R). Hover over the chart for daily values. On macOS 26 and later the app uses native Liquid Glass controls. In WidgetKit choose the saved design by its one-based position. Keep the app open for network updates. WidgetKit reads the last shared snapshot.
* Windows x64 requires Windows 10 version 2004 or later, Visual Studio 18 with the **WinUI application development** workload (`MSBuild.exe` and PRI tasks), .NET SDK and Python 3.11+ (with `tzdata`, `google-auth-oauthlib`, `keyring`, and `pyinstaller` in `desktop/.venv`). Run `./windows/build.ps1` in PowerShell for the packaged portable folder and `windows/build/Pulse-Windows.zip`, or run `dotnet test windows/Pulse.Tests/Pulse.Tests.csproj` for the C# core tests. For a direct self-contained WinUI 3 publish using Visual Studio `MSBuild.exe`:
  ```powershell
  & "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" windows\Pulse.csproj /t:Publish /p:Configuration=Release /p:RuntimeIdentifier=win-x64 /p:SelfContained=true /p:PublishDir="$PWD\windows\build\publish\" /v:minimal
  Copy-Item windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\Pulse.pri windows\build\publish\resources.pri -Force
  .\windows\build\publish\Pulse.exe
  ```
  In Settings, expand **Google Cloud setup** → **Import OAuth JSON…** to save your Desktop app OAuth JSON to `%USERPROFILE%\.pulse\client.json`, then choose **Connect account**. Windows widgets inherit **Currency** from Settings. Use **Widgets** → overflow menu → **Pin to desktop** for borderless, draggable desktop widgets with real translucent **Glass** acrylic that stay visible on Show Desktop and gestures (right-click for **Refresh**, **Always on top**, **Lock position**, **Edit widget**, **Open dashboard**, or **Remove from desktop**). Pinned widgets and their positions are saved in `preferences.json` and restored on launch; enable **Settings → Start with Windows** to launch Pulse automatically at sign-in. Closing the main window while widgets are pinned hides Pulse to the system tray (right-click the tray icon to open, refresh, or **Quit Pulse**).

## macOS dashboard

Overview, Apps and Reports share the publisher and app filters. Choose a publisher first to narrow the app list. Changing publishers resets the app selection. **Clear filters** returns to all publishers and apps.

Switching sidebar pages reuses the dashboard report. A different report source or breakdown can load separate data. The title shows the latest update time. Click anywhere on the Google Cloud setup row in Settings to expand it.

## macOS widget editor

Open **Widgets** and choose a template or **Edit** on a saved design. The editor keeps the preview beside the inspector. Switch between Small, Medium and Large and use the sun or moon to preview the other appearance. A warning indicates when the content exceeds the selected size.

- **Layout** controls component order, visibility, alignment, spacing and density. Switches leave the rows in place. The arrows swap adjacent visible items and skip hidden rows.
- **Style** controls backgrounds, colours, typography and chart appearance. Enable Chart, Growth or Goal in Layout to reveal its styling options.
- **Data** controls publisher and app filters, reporting periods, number formatting and widget behaviour. Enable Top apps or Goal in Layout to configure those components.

Enter a name, enable at least one component and wait for the preview to finish loading before selecting **Done**. **Cancel** leaves the saved design unchanged. **Reset template** restores the draft to its template defaults after confirmation.

The saved widget’s actions menu includes **Duplicate**, which starts an independent draft. Use **Export** from that menu and **Import** in the toolbar to transfer its design. When you reopen a design, hidden components appear below the saved visible ones.

## Reporting rules

* Deduplicate by the API publisher resource name before requesting reports. Keep network and mediation independent. Cache by connected account set, currency, source and breakdown. Reject incomplete or warning-bearing responses. Preserve the previous cache after failed refreshes.
* Request the selected currency directly from AdMob and use each publisher’s reporting time zone for desktop reports. Android and sample data use America/Los_Angeles. Sample rates are illustrative. Sum integer micros before formatting. Recompute CTR, match rate, show rate and eCPM using combined counts. A missing denominator displays a dash.
* Desktop 7-day and 30-day periods end yesterday. The Overview activity and ad unit panels compare the last seven complete publisher days against the preceding seven. Today and month to date include the partial day. Compare the immediately preceding equal-length interval. Month means month to date. The trend covers at least seven days by default. Goals use the day or month ending at the selected end date.
* The widget contract in shared/assets/studio.json defines strings, option lists and defaults. Parts is an ordered comma-separated subset. Family is Small, Medium or Large. Sample rows in sample.json contain publisher, app name and today's integer micros.
* Android uses WorkManager with the shortest configured refresh preference. On macOS Today checks every five minutes by default while Pulse is open. Choose 1, 5, 10, 15 or 30 minutes in Settings. Other periods have a separate interval. The refresh timestamp records when Pulse fetched the report. Google may update its estimates later. OS scheduling and API limits can delay updates.

## Verification and remaining work

Android JVM model tests exercise aggregation, rates, currencies, privacy, configuration round trips and invalid components. Run `python3 -m unittest discover -s desktop` with Python 3.11+ for offline tests of the desktop helper. The tests use synthetic data and mocked HTTP responses.

Run the macOS component regression checks from the repository root with the Swift compiler.

```sh
mkdir -p mac/build
swiftc mac/WidgetComponents.swift mac/Tests/ComponentChecks.swift -o mac/build/component-checks
mac/build/component-checks
```

Before relying on revenue figures, compare a closed date in the AdMob console with Pulse using the same time zone, source, currency, publisher and app. Repeat with a second sign-in sharing the publisher. Test expired consent, airplane mode after a successful sync, and account removal. Exercise TalkBack, VoiceOver and Narrator with enlarged text and resized widgets. The full cross-device and live-account test matrix remains outstanding.

The editor is a structured approximation. Actual OS widgets can omit lower components or clip content at small sizes. The Android widget simplifies typography and backgrounds. Native glass, gradients, chart labels, colors and density differ across targets. Store submission artwork, arbitrary color selection, multiple named app groups, and desktop custom date ranges are unfinished. Desktop widgets require the main process for fresh data. No notarized macOS package, Windows installer or release-signed Android build is included.
