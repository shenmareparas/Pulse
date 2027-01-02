# Working on Pulse

Read [the project context](PROJECTCONTEXT.md) and the root README before editing. Check the working tree and preserve unrelated changes.

## Development

- Keep the three user interfaces native. Put shared widget choices and template defaults in `shared/assets/studio.json`. Keep imported configurations backward compatible and test each renderer when adding fields.
- Keep editor changes in a draft until Done. Test Cancel, duplicate, reset, export and reimport with two independently configured widgets.
- In the macOS and Windows editors, keep component row identity and position stable when toggling visibility. Use explicit reorder actions for moves. Save only enabled names in the existing Parts format. Keep saved widget data and dashboard preferences separate.
- Keep sidebar navigation independent of report fetching. Check publisher changes, app selection and Clear filters on Overview, Apps and Reports. Use long synthetic labels to check truncation and keyboard focus.
- Keep account emails and publisher labels out of widget snapshots. Share the card renderer between the macOS editor and WidgetKit, and between the Windows editor, gallery thumbnails, and pinned desktop widgets (`WidgetCardControl`). On Windows, widgets inherit `Currency` from Settings (`SettingsCurrency` / `WithSettingsCurrency`). Check all three sizes, light and dark appearances, and the clipping warning.
- Deduplicate publisher resources before requesting reports. Keep network and mediation data separate. Sum integer micros before display and derive rates from combined counts.
- Keep client files, signing keys, access tokens and real reports out of Git, logs, exported templates and test fixtures. Use synthetic data or mocked responses.
- Preserve cached data on a failed refresh. Distinguish missing reports from zero earnings and label sample data clearly.

## Verification

Run `python3 -m unittest discover -s desktop` from the repository root (or `desktop\.venv\Scripts\python.exe -m unittest discover -s desktop` on Windows so `tzdata` is available). For Android, run `./gradlew testDebugUnitTest assembleDebug` from android with JDK 17 and Android SDK 35. For Windows core logic, run `dotnet test windows/Pulse.Tests/Pulse.Tests.csproj`.

Run the Swift component checks documented in README.md after macOS editor changes. Check that hiding a middle row and moving its visible neighbors leaves that hidden row in place.

When changing icons, preview the light and dark Icon Composer variants, check the Android adaptive and monochrome layers in the APK, and regenerate the Windows ICO from the SVG paths as documented in README.md.

Use `mac/build.sh` on macOS and `windows/build.ps1` on Windows. For direct Windows WinUI 3 publishing, keep `UseWindowsForms=false` in `windows/Pulse.csproj`, publish self-contained with Visual Studio 18 `MSBuild.exe`, and copy `Pulse.pri` to `resources.pri` in the publish directory as documented in README.md. Record which builds and device checks actually ran. For Android updates, compare the package, version code and signing certificate with the installed build before recommending an in-place update.

Update README.md for user-facing setup changes and PROJECTCONTEXT.md when architecture or verification status changes.

## Git commits

- Keep commit summaries (subject lines) concise and under 50 characters.
- Include a clear description body explaining what changed and what verification ran. Wrap body lines cleanly (~72 characters).
