<p align="center"><img src="docs/brand.svg" width="100%" alt="PocketDeck for Windows"></p>

<h1 align="center">One APK. Several Android test devices.</h1>

<p align="center">Install a test build on multiple Android virtual devices, one at a time.<br>PocketDeck closes the emulators it starts for a batch and leaves yours running.</p>

<p align="center">
  <a href="https://github.com/libi-dev/pocketdeck/releases/latest"><b>Download for Windows x64</b></a> &nbsp; · &nbsp;
  <a href="https://github.com/libi-dev/pocketdeck/releases/download/v0.1.0/PocketDeck-demo.html">Offline walkthrough</a> &nbsp; · &nbsp;
  <a href="#build-from-source">Build from source</a> &nbsp; · &nbsp;
  <a href="LICENSE">MIT license</a>
</p>

![PocketDeck queues an APK across three sample devices, leaves the existing emulators running and displays the activity log](docs/pocketdeck.gif)

*Simulated session in the Windows app. [Still image](docs/devices.png) · [Activity log](docs/activity.png) · [Setup screen](docs/setup.png)*

## Try it in a minute

1. Download the [Windows preview ZIP](https://github.com/libi-dev/pocketdeck/releases/download/v0.1.0/PocketDeck-v0.1.0-windows-x64.zip), extract it and open **PocketDeck.exe**. You can also [compile it locally](#build-from-source).
2. Leave **Demo mode** on. Three sample devices and a simulated build are already selected.
3. Click **Install APK**, then open **Activity**. The open phone stays running. The compact phone and tablet take turns starting and stopping.

The demo runs in memory without an Android SDK, a real APK or an account. On another platform, download the [single-file HTML tour](https://github.com/libi-dev/pocketdeck/releases/download/v0.1.0/PocketDeck-demo.html) and open it in a browser.

> [!IMPORTANT]
> **Developer preview.** The portable Windows executable is unsigned. The release includes SHA-256 checksums. The queue and interface have been tested with simulated devices. Live SDK compatibility still needs confirmation on disposable Android Virtual Devices (AVDs).

## What happens during a batch?

Imagine you have a debug build open on a phone and want the same APK ready on two more screen sizes. Select those three AVDs and confirm once.

| Device | Before | During the run | After a successful batch |
| --- | --- | --- | --- |
| Phone | Running | Check its identity and update the APK | Running |
| Compact phone | Stopped | Boot, wait for Android, install, stop | Stopped |
| Tablet | Stopped | Start after the compact phone disconnects | Stopped |
| Unselected devices | Any state | No install or power command | Unchanged |

- **One target selected** leaves the device open for hands-on testing.
- **Cancel queue** finishes the current device and skips the rest. It does not roll back completed installs.
- **Activity** shows individual results. An install error is recorded. An uncertain boot or failed shutdown halts the queue for review.
- **Identity checks** compare the selected AVD name against the emulator serial before install and stop. The device list excludes USB phones and network targets.

PocketDeck installs builds. Run your tests separately. Android Studio still handles AVD creation, editing and deletion.

## Connect your test environment

Use Windows x64 with .NET Framework 4.8. Use a trusted local SDK and **disposable development AVDs** without personal data.

1. Install [Android Studio and the SDK tools](https://developer.android.com/studio). Review and accept the [Android SDK terms](https://developer.android.com/studio/terms) through Google's setup process. Install **Android Emulator** and **Android SDK Platform-Tools**.
2. In [Device Manager](https://developer.android.com/studio/run/managing-avds), create one or more virtual devices. Make sure they boot successfully. Check [virtualization support](https://developer.android.com/studio/run/emulator-acceleration) if startup fails.
3. Open **Setup** in PocketDeck. Browse to the SDK root, typically `%LOCALAPPDATA%\Android\Sdk`. Check that it contains `emulator\emulator.exe` and `platform-tools\adb.exe`. Confirm that you trust the folder, then click **Connect SDK**.
4. Select devices, choose a trusted standalone `.apk`, review the file and names, then confirm **Install APK**. Use **Refresh** after changing devices elsewhere.

PocketDeck uses the current user's AVD configuration. It does not create profiles, download SDK components or sign you in. You can return to **Setup → Use demo devices** at any time between operations. Switching modes or closing the app leaves existing emulators open.

## Build from source

In PowerShell on Windows x64 with .NET Framework 4.8 and its framework compiler available, run

```powershell
git clone https://github.com/libi-dev/pocketdeck.git
Set-Location pocketdeck
.\build.ps1 -Test
.\build\PocketDeck.exe
```

The build uses the Windows framework compiler and WPF. No NuGet restore or Android SDK is needed for compilation or the automated checks. Tests use synthetic transports and temporary fixtures. UI previews are rendered under `build\screens`.

[How device selection works](docs/guide.md) · [Troubleshooting](docs/guide.md#troubleshooting) · [Contributing and live test checklist](CONTRIBUTING.md)

## Boundaries and privacy

PocketDeck targets local Android app development. It supports individual installable APKs, with `adb install -r` for updates. Split APK sets, AAB, XAPK and APKM packages are outside this preview. Updates can change application data. Stop commands can interrupt unsaved work.

PocketDeck keeps its activity log and SDK selection in memory. It has no telemetry or automatic update service. Google tools and Windows have their own storage and network behavior. Review device names, local paths and errors before sharing screenshots or logs.

## License

[MIT](LICENSE) covers the PocketDeck code and original documentation. The Android SDK, emulator, system images, platform tools and third-party apps are **not included**. Their respective licenses apply separately. See [SDK scope and notices](NOTICE.md).

PocketDeck is an independent project. Android is a trademark of Google LLC.
