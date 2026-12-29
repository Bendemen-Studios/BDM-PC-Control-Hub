# BDM PC Control Hub

**One Windows application for PC audio, RGB lighting, cooling, controllers, displays and gaming profiles.** Built by Bendemen Studios.

BDM brings compatible PC hardware and gaming controls together in its own interface. You can mix independent audio channels, control lighting across supported devices, monitor your system, manage case/GPU fans, use a gamepad with a virtual controller, and personalize your desktop or secondary LCD. The application runs locally on Windows.

[Download the latest verified release](https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases) · [Report an issue](https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/issues) · [Bendemen](https://www.bendemen.com)

## Features

| Center | What you can do |
| --- | --- |
| Home & Performance | View the hub dashboard, hardware status and workload/routing controls. |
| Audio | Mix Gaming, Retro Gaming, Media, Chat, Aux and Music independently; adjust master volume, mute, effects and output. |
| Audio: spatial | Experiment with stereo binaural/spatial processing and internal DSP sample rates. |
| Audio: routing & Games | Assign supported applications to audio channels, save game-specific settings and optionally automate profiles. |
| Lighting | Choose colors, brightness, speed and effects; discover available RGB hardware and control supported LEDs and zones. |
| Cooling | Read temperatures, RPM and supported PWM controls; test case fans or run conservative automatic GPU/case cooling. |
| Devices & Controllers | Inspect peripherals, manage supported mouse settings, map gamepads and create supported virtual controller outputs. |
| Wallpaper & LCD | Use a silent animated wallpaper, black, white and gold Sakura animation, or show local media/dashboard content on a secondary Windows display. |
| Updates | Check official GitHub releases, download and verify updates, and install after confirmation. |

SignalRGB users can use the optional [SignalRGB Bridge (Free / Pro) guide](docs/rc2510.md) alongside the existing native and OpenRGB options.

## Install

1. Open [GitHub Releases](https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases).
2. Choose a newer verified release compatible with your update channel and download `BDM-PC-Control-Hub-Setup.exe`. RC versions are prereleases.
3. Run the installer and open **BDM PC Control Hub** from the Start menu. Windows requests administrator permission for hardware access.
4. Configure the features you need; hardware writes and experimental controls require explicit approval.

The self-contained Windows x64 installer includes the normal application runtime, controller support files and the portable OpenRGB backend. **You do not need to install OpenRGB separately.** No new kernel driver is installed automatically by the Universal RGB integration. Some devices still require an official hardware driver to be installed separately, and the optional native audio/virtual-controller drivers have their own installation requirements.

### Requirements

- Windows 10 version 2004 or later / Windows 11, x64.
- Administrator permissions for the application; keep UAC and Windows security protections enabled.
- Compatible devices and their required Windows drivers. Feature availability depends on model, firmware, Windows permissions and other running software.
- Internet access for downloading updates. Local audio, device management and RGB features do not require a cloud account.

## Upgrade from BDM Audio Mixer

The standard new installation is `C:\Program Files\Bendemen\BDM PC Control Hub\BDM PC Control Hub.exe`. The installer retains its original application ID for upgrades, creates new shortcuts, and retires the old executable at the standard legacy location by renaming it to a backup. Close the old application (including its tray icon) before updating. Old program files are retained as a fallback; custom legacy paths may need manual cleanup.

On first launch the hub copies missing settings, audio and game profiles, routing rules and lighting canvas data from the old local application data folder into `%LOCALAPPDATA%/BDM PC Control Hub`. Existing hub settings win; originals remain untouched. Downloaded update caches are excluded. Existing enabled standard administrator startup tasks are retargeted on launch; a legacy registry-only startup entry requires enabling startup again. The backup tool supports both folder names.

### Administrator startup

On the first normal launch from the standard Program Files installation, the hub offers to create a per-user Windows Task Scheduler task. Choose Yes once to start with administrator rights at sign-in without another UAC prompt. Declining is remembered. The **Start with Windows as administrator** checkbox can enable or remove the task later. UAC stays enabled; launching manually may still require approval. Existing enabled standard tasks are carried forward during the rename.

## RGB lighting

### Unified RGB Studio (RC25.0)

Choose the backend at the top of **Lighting**, then scan, configure targets and apply the shared color/effect from the studio. Scan all enumerates the existing local adapters and offers the separate OpenRGB probe confirmation; WLED uses only a user-provided private address. Chroma and GameSense require their installed vendor services and are not directly enumerated. Stop RGB releases active lighting sessions without cancelling a fan-speed test. Original backend controls remain available for advanced configuration.

Sakura Black / White / Gold is now the default for both previous Sakura effect indices. Per-LED capable backends animate gold accents; uniform-color backends show a single animated color and static-only adapters still require Static.


### Universal RGB — no separate OpenRGB installation

BDM includes a separate, unmodified OpenRGB 1.1 portable backend and communicates with it via the public SDK. The BDM interface controls it; no separate OpenRGB window or SDK setup is necessary. It uses a session-specific loopback connection, not a LAN server.

1. Open **Lighting** and set your color, brightness, effect and speed.
2. In **RGB Device Manager · Bundled OpenRGB engine**, choose **Scan / refresh devices** and confirm hardware detection.
3. Select a detected device with direct-mode support. Ctrl+click to select multiple devices.
4. Choose **All LEDs** to synchronize them, or select a single device and target a **Single zone** or **Single LED** with the displayed zero-based index.
5. Click **Apply live lighting** and confirm. Change shared lighting settings while it runs for devices without a saved override.
6. Click **Stop** to release the backend. The last lighting mode or color may remain; restore it using your device's normal controls if necessary.

Supported effects include static color, rainbow, wave, breathing, audio-reactive lighting and Bendemen's Sakura Black / White / Gold pattern. Wave and Sakura use the device's reported LED order; a preview is not proof of physical lighting.

### Individual device profiles

- With the detector running and live lighting stopped, select one direct-mode device, set its color, effect, brightness, speed and audio settings using the shared controls, then click **Save selected profile**.
- Repeat for other devices. **Load selected profile** copies settings into the editor; **Remove saved profile** removes an override. Neither action writes to hardware.
- On subsequent scans, saved profiles are matched automatically against unique stable device identities. Choose **Select saved devices**, leave **Use saved device profiles when applying lighting** checked, then confirm **Apply live lighting**. Different devices can display different effects simultaneously. Uncheck the option to apply shared settings to all selected devices.
- The auto-refresh option queries the backend's exposed device list every five seconds while idle after your confirmed scan. Hardware that is not hot-plug detected by OpenRGB may require stopping and rescanning. During streaming, detected device-list changes stop the session instead of silently retargeting writes.
- The compatibility and diagnostics box distinguishes direct-mode devices, detection-only devices, profile matches and SDK acknowledgements. An acknowledgement is not proof that the LEDs visibly changed.

Profiles are local to the Windows user in `%LOCALAPPDATA%/BDM PC Control Hub/rgb-device-profiles.json`. A changed device location or LED geometry, or missing/ambiguous identity, can prevent matching. In that case use shared lighting or save a new device profile when identity is unique. Saved device profiles now include optional zone or LED targets. The last explicitly selected devices are restored by unique stable identity on a fresh scan; if no selection is saved, matched device profiles are selected by default; uncheck automatic selection or saved target restoration to override it. An explicit single-zone or single-LED selection takes priority. Profiles are restored after detection, not automatically written to hardware on Windows startup, resume or reconnection. The individual profile manager applies to the bundled OpenRGB backend; other lighting backends retain their existing controls.

### Other lighting backends

| Backend | Scope |
| --- | --- |
| OpenRGB portable | Devices exposed by the bundled SDK with supported direct mode, LED and zone counts. |
| Windows Dynamic Lighting / LampArray | Compatible Windows lighting devices; prioritize BDM in Windows settings if access is unavailable. |
| Native Razer Viper 8KHz | Experimental direct static logo color for the exact supported USB ID. |
| Native HyperX Alloy Origins | Experimental HP model 03F0:0591 lighting; Kingston 0951:16E5 remains detection-only on this native path. |
| Nollie USB controllers | Supported models and configured ARGB channel counts; exact model/LED limits apply. |
| Thermaltake / Lian Li USB | Selected supported fan-hub models and RGB zones; see the Cooling Center. |
| WLED | Discovered compatible private-LAN WLED controller. |
| Razer Chroma | Supported mouse lighting through the local Chroma SDK. |

Close competing RGB applications or disable their control before applying a BDM backend. Avoid simultaneous control of the same device. The native adapters are still available when you choose not to use the universal engine. Some devices are only detectable, not writable. BDM does not claim support for every product from a listed manufacturer.

## Audio mixer and game profiles

- Select an audio backend and a real playback device in **Audio**, then start the mixer at a low volume.
- Route apps separately in **Audio: routing** or via Windows sound settings. While auto-routing is enabled, explicit application rules take priority; unknown apps with an active playback session default to Gaming. Background processes without playback, system sounds and BDM itself are excluded from fallback. If the Gaming endpoint is disconnected or ambiguous, the app is left unchanged. **Music** has its own channel; Media mute and gain do not affect Music, but master mute/gain still apply.
- Adjust channel volume, effects and the output device. Use **Audio: spatial** to try spatial processing or leave it off for Windows spatial processing.
- Use **Games** to save profiles and enable automatic matching by executable if desired. Automatic hardware lighting is session-scoped and requires appropriate permissions and a compatible backend.
- If the output is silent, check the selected physical output, input endpoint and Windows per-app assignment. Stop unneeded competing mixers and avoid routing the mixer output back into its own input.

The native BDM audio driver is experimental. The app can also use existing VB-Audio Virtual Cable endpoints. Spatial processing and internal DSP settings do not guarantee bit-perfect output, native 7.1, or every advertised driver format; those require separate endpoint/playback validation.

## Cooling and hardware monitoring

Hardware and cooling telemetry start automatically by default on app launch, including tray startup. The Background settings allow each monitor to be disabled, and allow optional automatic low-level sensor scans. Automatic live fan control is separately opt-in, requires confirmation, skips crash recovery and checks for competing fan controllers. The existing conservative Auto curve and hardware safeguards are retained. The mixer retains its separate startup setting.


Open **Cooling**, scan hardware and select a positively identified running fan. Available actions depend on the exact sensor/controller. Automatic case and GPU modes use conservative thermal safeguards; supported USB hubs have separate controls for fan speed and RGB.

- Do not use competing fan-control software on the same hardware.
- CPU fans, pumps, unidentified headers and unsupported/zero-RPM fans are excluded from the software override.
- Verify that RPM and temperature remain reasonable while testing; stop and confirm that BIOS/vendor control has resumed. Restoration cannot be guaranteed after a hardware failure, driver crash or power loss.
- BDM never installs firmware or changes Windows security settings to access devices.

Sensor availability is hardware-dependent. Read-only diagnostics and a visible control are not evidence that a physical fan can be safely overridden.

## Controllers, peripherals and display customization

In **Controllers**, select a detected physical gamepad and inspect its input. Choose an available virtual-controller persona. HIDMaestro and supported ViGEmBus paths require the appropriate existing runtime/driver; HidHide integration is optional and requires the official tool. Verify outputs in Windows game-controller settings. Do not hide a physical controller until its virtual output works.

In **Devices**, use inventory and diagnostics to identify peripherals. Native mouse DPI/polling and lighting operations are limited to exact known hardware and remain experimental.

In **Wallpaper**, choose the built-in black, white and gold Sakura animation or a local supported silent-loop video. BDM uses a native WPF child desktop surface and detects both traditional WorkerW and newer Progman/icon sibling layouts. Explorer desktop attachment and monitor support still depend on Windows. If the desktop layer cannot be verified it does not create an overlay. In **LCD**, select an available Windows display and choose black (default), hardware dashboard, still image, GIF or muted local video. Use the existing JPEG export for unsupported proprietary USB LCDs; direct upload is not universal.

## Screensaver and LED blackout

Enable the Screensaver, set an idle delay and choose Sakura Black / White / Gold or black screen. With LED blackout selected, live, already confirmed RGB sessions send black frames until input returns, then resume prior effects without changing saved profiles. Static one-shot adapters and devices outside BDM control cannot be safely restored automatically. No new hardware ownership is acquired. This is not a Windows lock screen; automatic activation skips fullscreen applications and is suspended while Windows is locked or sleeping. Unlock, resume, monitor changes, settings changes and an explicit Stop restart the idle countdown. Input during screensaver window creation cancels activation before the RGB blackout.

## Updates and troubleshooting

The **Updates** tab supports stable, beta/RC and development feeds. It checks the official repository, validates the manifest, verifies the installer digest and trusted pinned publisher, and requests confirmation before installation.

If a feature does not work:

- Confirm your exact device model/USB ID and whether it is listed as control-capable rather than detection-only.
- Close competing RGB/fan controllers, rescan, and try a static color before enabling animation.
- Confirm Windows Dynamic Lighting permissions, or use the appropriate native/Universal RGB backend.
- If the Universal RGB backend is missing, install the complete BDM package instead of copying only the executable.
- For unsupported or failing hardware, open a GitHub issue with the BDM version, Windows version, exact model, relevant status message and reproduction steps. Remove personal identifiers, device serial numbers or private paths from shared diagnostics.

Selections, checkboxes, audio mixer changes, shared lighting, wallpaper and LCD preferences are automatically saved locally. Slider/text edits are coalesced briefly; temporary hardware approvals and automatic game-profile overrides are not saved as startup consent. Settings are stored locally under `%LOCALAPPDATA%\BDM PC Control Hub` (some legacy audio settings preserve their original location). Use the included settings backup utility before troubleshooting or updating. Uninstall through Windows Apps; separately installed drivers have their own removal procedures.

## Build and contribute

The application is a C#/.NET 10 WPF project. The complete app/installer build uses a Windows x64 development machine with .NET 10 SDK and Inno Setup 6; the separate experimental driver requires the matching WDK.

```powershell
git clone https://github.com/Bendemen-Studios/BDM-PC-Control-Hub.git
cd BDM-PC-Control-Hub
dotnet run --project tests/UpdatePolicyTests.csproj -c Release
.\validate-build.ps1 -SkipDriver
.\Build-Installer.ps1 -UnsignedPreview
```

The build retrieves pinned controller components and the official portable OpenRGB archive, verifies its digest and bundles its corresponding source and notices. GitHub Actions runs protocol/policy tests, transport tests, the Windows app build, a no-hardware OpenRGB SDK handshake test, and installer creation. The existing signing workflow publishes verified installers when configured; unsigned previews are not updater releases.

Hardware/driver runtime validation is separate from build checks. Use disposable test VMs for the experimental audio kernel driver; do not install test-signed drivers on a daily-use PC.

## Documentation and licenses

- [Universal RGB architecture and limitations](docs/rc248.md)
- [Native RGB expansion](docs/rc247.md)
- [Cooling safety and model limits](docs/rc243.md)
- [Installer workflow](docs/rc164-installer.md)
- [Windows validation](docs/windows-validation.md)
- [Experimental native driver](driver/README.md)
- [Historical release notes](docs/release-history.md) and [GitHub Releases](https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases)

BDM is developed by Bendemen Studios. The separate bundled OpenRGB component is GPL-2.0 licensed; the installer includes its upstream source archive and license notice. BDM uses its published SDK, rather than copying the OpenRGB interface. Other dependencies retain their respective licenses; see their bundled notices and [hardware integration notices](THIRD-PARTY-NOTICES-COOLING.txt).
