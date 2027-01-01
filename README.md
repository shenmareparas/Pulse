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

## Google access

Enable the [AdMob API](https://console.cloud.google.com/apis/library/admob.googleapis.com) in your own Google Cloud project. Configure Google Auth Platform and add your own Google users as test users when appropriate. Android requests only admob.readonly. The desktop helper requests admob.readonly and admob.report. Consent, API availability, Google account permissions, and an existing AdMob publisher are required. Sign in separately on each device.

* For Android open Settings → One-time Google Cloud setup → Show instructions. The shortcuts open Google Cloud in your browser. Choose External for a personal Google account, add each sign-in email under Audience → Test users while testing, and add https://www.googleapis.com/auth/admob.readonly under Data Access. In Clients create an Android OAuth client for `studio.pulse`. The supplied debug APK uses SHA-1 `BE:F9:62:B2:AF:57:70:74:59:93:52:C9:09:4F:BE:E4:4C:EF:7F:BF`. For a local build use `./gradlew signingReport`. Google Play services holds credentials. Use Settings → Connect Google account on a device with Google Play services.
* For desktop download a **Desktop app** OAuth client JSON file to `~/.pulse/client.json` on macOS or `%USERPROFILE%\.pulse\client.json` on Windows. Keep it private. Settings opens the system browser with a temporary loopback callback. The packaged Python helper uses Google's OAuth library and stores credentials in macOS Keychain or Windows Credential Manager. Account removal is local. Revoke the app in Google Account permissions to withdraw consent.

Reports, widget snapshots, app names, and preferences are local and unencrypted. Privacy mode masks displayed values. It does not encrypt data. Exported widget JSON includes filter identifiers and design names. The app exports configuration fields only. Never enter secrets in design names.

## Desktop build recipes

These targets have not been compiled or signed in the Linux workspace. Each native UI starts a local subprocess for AdMob, SQLite and OAuth. The helper uses stdin and stdout for JSON and exits after each request. No hosted service is required.

* macOS 14 or later requires Xcode 15 or later, XcodeGen, Python 3.12 and a signing team. Register the app, extension and shared app group from mac/project.yml and the entitlements, changing the identifiers consistently if necessary. Run `TEAM_ID=YOUR_TEAM mac/build.sh`. The script targets mac/build/Pulse-macOS.zip. In WidgetKit choose the saved design by its one-based position. Keep the app open for network updates. WidgetKit reads the last shared snapshot.
* Windows x64 requires Windows 10 version 2004 or later, Visual Studio with Windows App SDK tooling, .NET 8 and Python 3.12 with the py launcher. Run `./windows/build.ps1` in PowerShell. The intended output is an unpackaged portable folder and windows/build/Pulse-Windows.zip. Use Open in Widgets for floating windows. Double-click the tray icon to restore the dashboard.

## Reporting rules

* Deduplicate by the API publisher resource name before requesting reports. Keep network and mediation independent. Cache by connected account set, currency, source and breakdown. Reject incomplete or warning-bearing responses. Preserve the previous cache after failed refreshes.
* Request the selected currency directly from AdMob and use America/Los_Angeles for all dates. Sample rates are illustrative. Sum integer micros before formatting. Recompute CTR, match rate, show rate and eCPM using combined counts. A missing denominator displays a dash.
* Periods include the end date. Compare the immediately preceding equal-length interval. Month means month to date. The trend covers at least seven days by default. Goals use the day or month ending at the selected end date.
* The widget contract in shared/assets/studio.json defines strings, option lists and defaults. Parts is an ordered comma-separated subset. Family is Small, Medium or Large. Sample rows in sample.json contain publisher, app name and today's integer micros.
* Android uses WorkManager with the shortest configured refresh preference. Desktop refresh timers run while the application is open. OS scheduling and API limits can delay updates.

## Verification and remaining work

Android JVM model tests exercise aggregation, rates, currencies, privacy, configuration round trips and invalid components. Run `python3 -m unittest discover -s desktop` with Python 3.11+ for offline tests of the desktop helper. The tests use synthetic data and mocked HTTP responses.

Before relying on revenue figures, compare a closed date in the AdMob console with Pulse using the same time zone, source, currency, publisher and app. Repeat with a second sign-in sharing the publisher. Test expired consent, airplane mode after a successful sync, and account removal. Exercise TalkBack, VoiceOver and Narrator with enlarged text and resized widgets. These device and live-account tests are outstanding.

The editor is a structured approximation. Actual OS widgets can omit lower components or clip content at small sizes. The Android widget simplifies typography and backgrounds. Native glass, gradients, chart labels, colors and density differ across targets. App-store icons, arbitrary color selection, multiple named app groups, and desktop custom date ranges are unfinished. Desktop widgets require the main process for fresh data. No notarized macOS package, Windows installer or release-signed Android build is included.
