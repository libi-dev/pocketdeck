# Running a test install

For a first run, leave **Demo mode** on and click **Install APK**. Open **Activity** to see which devices the queue starts and stops. [Return to setup instructions](../README.md#connect-your-test-environment) when you're ready to use a local SDK.

## Which device gets the APK?

PocketDeck asks the selected SDK for its AVD list. It reads local emulator serials from ADB and checks each emulator's AVD name. USB phones and network targets are excluded from the queue. Two running instances with the same name are ambiguous. Close the duplicate before installing.

You can repeat the checks in PowerShell. Adjust the SDK path and replace the example serial with one from your own device list.

```powershell
$sdk = Join-Path $env:LOCALAPPDATA 'Android\Sdk'
$adb = Join-Path $sdk 'platform-tools\adb.exe'
& "$sdk\emulator\emulator.exe" -list-avds
& $adb devices
& $adb -s emulator-5554 emu avd name
& $adb -s emulator-5554 shell getprop sys.boot_completed
```

Even a device refresh can start the local ADB server. Use a single trusted SDK with the default local server. Avoid running concurrent tools that start or replace emulators during a batch.

## What changes on disk?

- **Start** launches an existing AVD. Normal emulator disk writes and snapshot settings apply.
- **Install APK** waits for boot completion and rechecks the AVD name, then runs `adb -s SERIAL install -r APK`. An update can change the app's data. Use disposable test profiles.
- **One selected device** stays open after installation so you can launch your app manually.
- **Multiple selected devices** run in list order. PocketDeck tries to stop each emulator it launched for the batch, even after a failed install. Already-open devices stay open. A stop checks the name again, runs `adb -s SERIAL emu kill` and waits for the serial to disappear.
- **Cancel** ends the queue after the current device. It leaves completed installs in place. Check Activity for per-device failures.
- **Close** discards PocketDeck's in-memory history. The installed apps and AVD files belong to your SDK environment.

## Troubleshooting

| Symptom | First check |
| --- | --- |
| Empty list | Check the selected SDK root and run `-list-avds` as the same Windows user. Use simple AVD names with letters, digits, underscores, dots and hyphens. |
| AVD fails to boot | Start it once in Device Manager. Check virtualization, free space and available memory. PocketDeck looks for a free port pair between 5554 and 5585. |
| Boot timeout or identity changed | Inspect the emulator window. A boot timeout can leave it open. Verify the device and refresh before retrying. |
| Signature or version conflict | Check that the APK uses the right signing key and version for that test install. PocketDeck never uninstalls the existing app for you. |
| Missing split or ABI error | Build a standalone APK compatible with the AVD's architecture and API level. |
| Queue paused during shutdown | Check which device is still running, close it if appropriate, then refresh and select the unfinished targets. |

For a reproducible issue, share the smallest redacted failure message and the state of the affected devices. [Reporting guide](../CONTRIBUTING.md).
