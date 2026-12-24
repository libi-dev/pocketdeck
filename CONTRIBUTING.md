# Contributing to PocketDeck

The most useful feedback for the preview is a reproducible test with disposable Android Virtual Devices. A report of a successful run is useful too. Please include the Windows version, SDK tool versions, API levels, approximate device states and what happened.

## Local checks

From PowerShell in the repository root run `.\build.ps1 -Test`. This builds the app, runs synthetic tests and renders the demo screens in `build\screens`. Check the screens when changing the interface. The build uses .NET Framework and WPF on Windows x64.

- Keep process invocation in `src/Commands.cs` and SDK handling in `src/Android.cs`.
- Update `tests/Check.cs` when changing queue, identity or failure behavior. Use the in-memory transport in `src/Sample.cs` for device fixtures.
- Keep screenshots synthetic and SDK files out of the repository. Describe how you tested your change.

## Live test checklist

Use two disposable AVDs with different names and a small standalone APK you built. Keep credentials, production data and personal accounts off both devices.

1. Start A in Android Studio. Leave B stopped. Confirm the two states in PocketDeck.
2. Install on both. Verify A stays open and B stops after the install. Start B manually to verify your build.
3. Stop B. Select B alone and install again. Verify it stays open.
4. Try cancelling a batch during the first install. Verify no subsequent install starts.
5. Review Activity for the outcome. Redact paths, serials, app identifiers and device names from any shared output.

If a result surprises you, include the exact steps and expected behavior. Never attach APKs, SDK packages, signing keys, emulator directories or unedited logs.

This preview was developed with assistance from OpenAI Codex. Review changes and check the stated test coverage before using them with real devices.
