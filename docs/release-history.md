# Historical release notes

Archived version-by-version notes from the original README. These describe the state of each historical release, not the current application. For current instructions, see the [README](../README.md).

# RC18.4 – Independent lighting

External RGB CLI/server removed. Direct WLED supports existing live effects and reservations for one verified LAN controller. Chroma and GameSense still require their vendor SDKs. HyperX/MSI are discovery only. No new raw HID writes. Windows build pending. Historical notes below describe older releases.

# RC16.0 Preview - Advanced Spatial Audio

Multichannel wet/dry strength with smoothing, continuous filter history, and active per-channel spatial diagnostics. Driver unchanged from RC15.8. Stereo output only; no native Windows object audio or DTS integration. Windows compilation and listening tests pending.

# RC15.8 Preview - Native PCM format tables

Experimental driver source only. VM testing required. See docs/native-pcm-rc158.md.

# RC15.7 Preview - Native format diagnostics
Read-only endpoint mix-format inspection and explicit target contract. Driver C++ unchanged; native multichannel and 192 kHz are not implemented. Shared output remains stereo. Windows build and VM tests pending.

# RC15.0 - Hi-Fi DSP and session-scoped automatic RGB profiles

- Select 44.1/48/96/192 kHz stereo internal DSP; shared WASAPI output can resample. No bit-perfect guarantee. BDM spatial processing remains at 48 kHz. Retro input requires stereo 48 kHz. Existing multichannel input downmix is retained; native 5.1/7.1 endpoints and native 192 kHz driver formats are NOT implemented. Driver unchanged.
- RGB: discover devices, enter BDM priorities, disable competing lighting on those devices, arm automatic takeover for this session, and enable automatic game profiles. Matching saved profiles may start lighting without a second prompt. Reservation is invalidated on rediscovery, executable change or new vendor process; no forced vendor takeover, exclusive lock or firmware changes. Stop leaves last color. Existing three-second write interval retained.
- Windows build, driver and hardware tests required. No GitHub publication.

# RC14.5 combined game profiles
Save by process name, opt in to automatic lighting settings and optional live audio (Music remains independent). Device priorities are preferences, not exclusive hardware locks. Matching discovery listing required; no automatic hardware writes or saved permission. Existing driver unchanged. Windows build and hardware testing pending.

# RC14.3 Vendor integration

Experimental SteelSeries GameSense local HTTP integration: explicit registration, manual activity event and stop. Configure effects in GG. No direct HID access, no automatic events. Other vendor SDKs remain pending. Existing OpenRGB guards remain. Windows compilation and hardware validation pending.

# RC14.1 - RGB effect previews and local profile

Static, Rainbow, Wave and Breathing previews with brightness and speed. Save/load one local preview profile. No automatic hardware writes or saved exclusive permission. Manual static hardware control retains RC14.0 guards. Hardware effects and vendor SDKs remain pending.

# RC14.0 - guarded RGB control preview

Monitor-only by default. Manual static color via existing localhost OpenRGB server, explicit one-shot consent, device index and unchanged discovery list, known vendor process block and three-second rate limit. No vendor SDK adapters, automatic effects, profile restore or audio sync yet. Process detection is heuristic and cannot guarantee exclusive access; do not use direct control with vendor software or Dynamic Lighting controlling the device. OpenRGB server configuration is outside BDM control. Driver and driver package version remain unchanged. Windows compilation and hardware tests pending.

# BDM PC Control Hub RC13.17

Foundation: dashboard, RGB tab, manual OpenRGB CLI client discovery via localhost SDK server, color preview, Windows Dynamic Lighting shortcut. No hardware writes or automatic scanning at startup. Install OpenRGB separately. Existing audio settings path, executable, installer AppId and driver remain compatible. Build-App.cmd builds the app; Build-Installer.cmd builds the renamed setup. Windows compilation and RGB device testing pending.

# RC11 - Unified installer preview

App-only: run install.ps1. Experimental combined installation in a disposable Windows VM only: build driver with driver/build-driver.ps1, prepare a signed base INF package, then run elevated install.ps1 -IncludeDriver -ConfirmDisposableTestVM -DriverPackage <directory> -Devcon <path>. No signing bypass or boot changes. Componentized extension/APO packages are not installed automatically; full package integration remains open. Use uninstall.ps1 to remove app, optionally -RemoveDriver -ConfirmDisposableTestVM for exact BDM hardware ID. Settings and driver store retained. No Windows execution or signature verification performed here.

# RC10.1 - Independent Music channel
Preserves RC9 native endpoint prototype and manual routing suggestions. Adds live input format diagnostics, bounded external HRIR dataset validation, complete-bank fallback (no mixed measured/synthetic speakers), and prevents double spatial processing of multichannel input. Music is an independent stereo channel with its own gain, mute and effects. Media gain and mute do not affect Music. Master gain and mute still apply. Existing channel indices and saved settings are preserved; live automatic game profiles continue to exclude Music. External Windows spatial processing can still affect the final output. Internal DSP remains 48 kHz float; higher-rate capture is resampled using existing WDL provider. No Steam Audio SDK or measured dataset bundled. Driver remains stereo prototype; no claim of native 7.1 or 192 kHz. No Windows build, hardware verification or signing performed. See driver/README.md. Do not install on daily-use Windows.

## RC12 stability preview
- Ignore delayed capture/output/protection callbacks from earlier engine sessions.
- Continue cleanup if a capture or output Dispose throws.
- Reject non-finite gain values and exclude common external cable outputs.
- Deterministic PCM ring stress test (400,000 iterations across four frame sizes). This ring is a standalone prototype, not the live WaveRT transport.
- Windows WPF/WDK compilation, signing, endpoint playback, CPU and latency measurements remain required. No production installer or native surround/192 kHz certification is provided.

## RC13 - Windows build validation
Run `powershell -ExecutionPolicy Bypass -File .\validate-build.ps1` on a Windows development machine with .NET 10, Visual Studio and compatible WDK. It builds the mixer and driver separately and saves logs and summary.json in validation-results. It does not install drivers or alter security settings. Endpoint enumeration is diagnostic only. Use -SkipDriver for app-only compilation. No Windows build was executed in the Linux authoring environment. Native surround and signing remain open.

## RC13.1 build environment hotfix
Selects a complete matching WDK/SDK and explicitly targets its version; defaults to native x64 MSBuild. Prints validator availability and retains INF/API validation and signing requirements. The latest RC13 log already reached driver validation after WDK installation, so upstream MIDL and APO project settings are preserved rather than rewritten speculatively. Run `powershell -ExecutionPolicy Bypass -File .\validate-build.ps1` in a fresh extracted folder. Optional driver-only command: `powershell -ExecutionPolicy Bypass -File .\driver\build-driver.ps1 -KitVersion 10.0.28000.0`. No Windows build or installation was performed for this hotfix. Do not install on a daily-use PC; use a disposable VM and a properly signed package.

### RC13.2 personal-use deployment preflight
Run `powershell -ExecutionPolicy Bypass -File .\driver\check-deployment.ps1` after building. This read-only check reports certificate trust, boot settings, HVCI and kernel catalog verification. It does not import certificates, change security settings or install drivers. The experimental installer still requires a disposable test VM; personal use does not establish driver safety. Runtime HVCI compatibility, rollback and endpoint audio tests remain outstanding.

### RC13.3 Personal Driver Installer (experimental)
Fixed default deployment path on Windows PowerShell. `driver/install-personal-test.ps1` is an opt-in disposable VM installer; it requires a snapshot, existing test-signing configuration, signed Devcon and a matching local WDK certificate. It never changes boot settings. It verifies the catalog and kernel signature, installs the base INF and checks six endpoint names. On failure it attempts to remove newly created BDM devices and newly trusted certificates; driver-store packages may remain. Restore the VM snapshot for complete rollback. Existing `uninstall.ps1 -RemoveDriver -ConfirmDisposableTestVM` removes BDM devices and the app, not certificate trust or driver-store packages. Restore the snapshot to remove those. Extension/APO installation, actual playback, HVCI compatibility and Windows execution of the new installer are unverified. Do not use on a daily PC yet.

### RC13.4 Portable Driver Installer
Hyper-V disposable guest only. Preserve existing compiled package and tools directory when overlaying this update. Installer requires explicit expected certificate thumbprint, public CER matching catalog signer, valid signatures on DevCon and SignTool, and existing test signing mode. No boot changes are performed. Checkpoint before installation. Use `driver/install-personal-test.ps1 -ConfirmDisposableTestVM -TrustLocalTestCertificate -ExpectedThumbprint <thumbprint>`. Device and newly added trust entries are rolled back on failure; driver store may remain. Windows execution and HVCI compatibility unverified.

### RC13.5 Test Signing Compatibility
The Hyper-V-only installer verifies test catalog membership using Authenticode policy (/pa), not production kernel policy (/kp). Windows still decides whether the driver loads. Production diagnostics retain /kp by default; use -TestPolicy for test diagnostics. No boot changes are made by the installer. Restore the VM checkpoint if rollback is incomplete. Windows execution is untested.

### RC13.6 diagnostic VM patch
Merge the patch into the existing project root, preserving tools and compiled package. Right-click Install-BDM-Test.cmd and run as administrator. Confirm checkpoint and certificate trust by typing YES. The wrapper pins the certificate thumbprint from the current test build; a different certificate requires an explicitly reviewed thumbprint. Diagnostics are saved under validation-results/install-* before rollback, including endpoint properties, root device properties and SetupAPI tail. Endpoint polling now allows 90 seconds. No endpoint renaming, capture removal or C++ changes are made until actual endpoint properties are known. Windows execution is untested. VM only.

### RC13.7 kernel stability candidate
USB sideband and Bluetooth HFP bypass compile definitions removed consistently from both kernel projects. The USB PowerRelations handler is consequently excluded by its existing conditional compilation. The empty-list diagnostic is downgraded to verbose if that feature is ever re-enabled. Assertions are not globally disabled. The WDK supplies _DbgPrintF; its runtime behavior was not verified. This is a targeted mitigation, not proof of root cause. Debug builds and all six static render endpoints remain. Build-BDM.cmd rebuilds the mixer and driver on Windows and exports BDM-VM-Package with matching symbols, public certificate, tools and hash manifest. Copy only the fresh output to a checkpointed Hyper-V guest, then run Install-BDM-Test.cmd elevated. Never install on the host. Existing endpoint naming and playback are not yet verified. No Windows compilation or runtime test was possible here. Restore checkpoint after a crash; script rollback cannot run during a bugcheck.

### RC13.8
Guard eight sideband-only volume/mute branches consistently with their declarations. Windows build and runtime validation pending. VM only.

### RC13.9 — Automatic Certificate Management
Build-BDM.cmd runs the driver signing preflight under the current Windows user. It selects a valid self-signed WDK test certificate with a private key and code-signing EKU, tests signing a disposable executable copy with the matching x86 WDK SignTool and page hashes, and creates a dedicated local certificate only if necessary. No host trust stores or boot settings are modified. MSBuild receives the selected TestCertificate and TestSign mode; the resulting SYS and catalog signer must match before packaging. The VM manifest version check is also corrected. Only the public certificate is exported. Run as the same Windows account that owns the signing key. If signing still fails, preserve the MSBuild output; WDK property handling and kernel stability require Windows validation. Never install on the physical host.

### RC13.11 - Certificate preflight hotfix
Use a fresh unsigned probe DLL, capture native exit code before logging, check signer identity, and prefer existing dedicated BDM certificates. No host trust changes. Windows build and VM runtime validation pending.

### RC13.11 build hotfix
Explicit SHA256 DriverSign metadata for all seven WDK projects; generated x64 Debug outputs are cleaned and checked for write access before Build. No ACL changes or signing bypass. Extract into a fresh user-writable folder if old output is locked. Windows build and VM runtime still require validation.

### RC13.12 - Driver packaging fix
Inf2Cat uses local time to match StampInf. The build logs local and UTC dates and checks all three generated INF DriverVer dates before exporting the signed package. No clock changes or validation bypass. Windows build and VM runtime remain untested.

## RC13.13 UI refresh
Responsive bounded dashboard, channel cards, tabs and dark controls. Build-App.cmd publishes only the app. Driver source unchanged from RC13.12. Windows UI runtime validation pending.

## RC13.14 Windows installer
Install Inno Setup 6 from https://jrsoftware.org/isdl.php, then run Build-Installer.cmd. The self-contained x64 app installer is generated in dist/BDM-Audio-Mixer-Setup.exe. It installs to Program Files, registers an uninstaller and Start menu shortcut, and offers a desktop shortcut. Enable per-user startup in the app itself. Disable startup in any previous portable copy before installing. Close the app before uninstalling and disable its startup option first. Settings in LocalAppData are preserved. No driver, certificate or boot configuration is included. The installer is unsigned and automatic updates are not implemented. Windows build and installer execution remain to be tested.

## RC13.15 VM installer fix
Supports existing RC13.12 through RC13.15 build manifests with original hash and certificate checks. Empty endpoint classes are handled by filtering present devices. Elevation requested automatically in Hyper-V; audio services checked. Driver source unchanged. Windows runtime validation pending.

## RC13.16
VM-only diagnostic patch: records endpoint IDs, registry properties, state and parent before rollback. Requires six distinct active new render endpoints with matching names. Does not guess channel mappings or change driver binaries; capture removal deferred until identity is confirmed. Existing RC13.12-15 packages supported. Windows execution pending.

## RC14.3 experimental live RGB
Explicit opt-in, verified discovery listing, up to eight selected indices, sequential static color updates at least three seconds apart, Rainbow/Breathing approximations, stop on detected vendor process or listing change. Wave remains preview-only. No automatic restoration; last color can remain. In-flight CLI calls may finish after stop. Process detection is not exclusive ownership. Windows build and hardware tests pending.

## RC14.4 - Audio reactive RGB and BDM priority
Master or individual channel peak and approximate 150 Hz low-pass bass drive color brightness. Audio must be running; no extra capture. Profiles store source and sensitivity. BDM priority allows existing vendor processes after explicit confirmation that selected devices are reserved for BDM. New vendor processes stop live writes. This is not OS-enforced ownership; disable competing lighting per device first. Three-second write interval retained; not beat-synchronous. No driver changes. Windows build and hardware tests pending.

## RC15.1 - Conflict resolution and Peripheral Center preview
Opt-in session approval permits graceful closure of the interactive SignalRGB application after a failed live RGB write. No forced kill, services, or automatic retry; a write failure is not proof of contention. Other vendor suites remain untouched. HID registry inventory may include disconnected devices. Device profiles store desired DPI, polling, macros and mappings locally; no hardware application or macro execution yet. Windows pointer speed can be applied separately. Native surround driver remains unchanged. Windows build and hardware tests required.

## RC15.2 partial implementation
Static lifecycle colors for session lock/unlock and normal BDM exit, with saved settings and manual startup test after session reservation. No pre-login or guaranteed OS shutdown lighting. Live RGB retries once after successful approved SignalRGB closure and device revalidation. Razer Viper 8KHz, HyperX Alloy Origins and MSI A520M PRO native hardware DPI, polling, onboard memory and macro execution remain unsupported. No pump or fan control changes. Windows build and hardware tests pending.

## RC15.3 Viper foundation
Present-only HID enumeration for VID 1532 PID 0091, local validated five-stage DPI and polling profile. No native hardware writes, onboard memory or Synapse shutdown. Existing driver unchanged. Windows build and hardware validation pending. References: https://github.com/openrazer/openrazer/issues/1426 and https://mysupport.razer.com/app/answers/detail/a_id/4007 . OpenRazer is Linux software; its protocol is not a validated Windows transport.

## RC15.5 diagnostic preview
Adds present-only Kingston/HP HID candidate inventory and Viper polling protocol preview. Neither sends hardware commands. Model identity, Windows HID transport, DPI, onboard memory and per-key writes remain unvalidated. Polling protocol reference: https://github.com/openrazer/openrazer/issues/1426 . Existing driver unchanged.

### RC15.5 experimental native polling
Capture evidence: Viper 1532:0091 USB SET_REPORT 0x0300, interface 0, 90-byte payload; class 00 commands C0 (query) and 40 (set), two arguments profile slot and rate divisor. Windows HID feature transport is untested and may be inaccessible on the mouse collection. Explicit single-slot write only, with pre-read and post-read; no automatic retry or firmware writes. Persistence is unknown. DPI stages, HyperX writes, macros and onboard memory management remain unimplemented. No captures or personal input data are bundled.

## RC15.6 conflict handling preview
Session-approved interactive Synapse and NGENUITY process names may now receive a graceful close request after a failed live RGB write. No forced termination, MSI processes, services or process trees. Each PID is attempted once per approval. A failed write is not proof of contention; approval is required. Tray-only applications may not close. Native polling remains experimental; DPI, macros and onboard storage are not implemented. Windows build and hardware tests pending.

## RC16.1 production readiness
See [production readiness](production-readiness.md). No production driver binary or installer is supplied.

## RC16.2 stability validation
Added read-only Hyper-V endpoint and event collector, packaged with VM build. See docs/rc162-stability.md. Windows execution pending.

## RC16.2.1
See [VM hotfix notes](rc1621.md).

### RC16.2.2 diagnostic recording
Build only the app with Build-App.cmd; existing RC16.2.1 driver can remain installed. Open publish/BdmAudioMixer.exe in the VM basic session. Refresh devices, select 48 kHz and spatial Off, then Record diagnostic WAV. Play Windows test tones one channel at a time; channel meters are post-gain. Stop Audio finalizes the mixed stereo PCM16 WAV in Documents/BDM Diagnostics (automatic stop at 60 seconds of recorded audio). Recording is explicit and local; use test tones only. No physical output is needed. This is a diagnostic sink, not proof of physical routing or real-time performance. Endpoint matching retains RC16.2.1 hardware and interface identity checks. Windows build and runtime testing remain required.

## RC16.3 - Dedicated test signing
Run Build-BDM.cmd on the Windows build PC. The signing preflight creates or reuses only the dedicated WDKTestCert Bendemen BDM Audio Driver Test certificate in CurrentUser/My, with a non-exportable RSA key and SHA-256 signing. Only the public CER is exported. Copy BDM-VM-Package to a disposable Hyper-V guest, compare the thumbprint, remove the previous BDM device or restore a clean checkpoint, then run Install-BDM-Test.cmd. Test signing must already be enabled in the guest. No host trust or boot settings are changed. Production verification remains separate; this is not Microsoft signing.

## RC16.4 Production Installer
See [installer workflow](rc164-installer.md). App-only setup and separate gated production driver preview; test VM workflow retained.

## RC17.0 Hardware Monitoring
Manual Start/Pause in Hardware tab. Read-only WMI telemetry for CPU, RAM, GPU engines, motherboard, fixed volumes, ACPI zones and firmware fan information. Unsupported sensors remain unavailable. No measured fan RPM or dedicated GPU/CPU temperature guarantee. No kernel changes. Build-App.cmd or Build-Installer.cmd; Windows build and validation pending.

## RC18.0 Cooling Center
See [Cooling Center](rc180-cooling.md). Preview and ACPI warnings only; actual cooling stays with firmware/vendor.

## RC18.1
See [release notes](rc181.md). Build using Build-Installer.cmd. Driver unchanged.

## RC18.2
See docs/rc182.md.

## RC18.3
Experimental local Razer Chroma REST SDK static mouse lighting, heartbeat and explicit release. Requires Razer Chroma SDK, not OpenRGB. No raw HID color writes. HyperX and MSI remain discovery only without a compatible backend. Windows build and hardware tests pending.

## RC18.5 Native Viper diagnostics
Lighting > Razer Viper 8KHz - native diagnostics reads HID capability metadata without vendor software. No native RGB writes are enabled. Chroma remains optional. Windows build and device validation required.

## RC18.6 HyperX diagnostics
Lighting: Inspect HyperX HID and save report. Read-only capability enumeration for VID 03F0 PID 0591; no RGB writes or per-key protocol implemented. Existing effects remain available for previews and supported backends.

## RC18.7 - MSI lighting diagnostics
Lighting > MSI lighting - native diagnostics: inspect and export motherboard, USB/HID candidates and competing processes. No RGB writes, zone detection or cooling changes. OpenRGB remains absent. Windows compilation and physical tests pending.

## RC18.8
See [synchronization preview](rc188.md).

## RC18.9
See docs/rc189.md for the interactive preview canvas.

## RC19.0
Unified game profiles preview: see docs/rc190.md.

## RC20.0 Unified Peripheral Center
See [RC20.0](rc200.md).

## RC21.0
See [installer preparation and backup](rc210.md).

## RC21.1
See [native hardware integration preview](rc211.md).

## RC21.2
Native Viper DPI read preview; see docs/rc212.md.

## RC21.3
HyperX offline USB feature report analysis; see docs/rc213.md.

## RC21.5
MSI offline control-request comparison: see docs/rc214.md. No physical RGB writes.

## RC21.5
Read-only cooling inventory and ACPI-driven curve simulation. BIOS retains physical cooling control. See docs/rc215.md.

## RC21.6
See [update preview](rc216.md).

## RC21.7
Stability fixes and regression checklist: [docs/rc217.md](rc217.md). Windows build pending.

## RC22.1
Viper DPI backup and comparison preview; see docs/rc218.md.

## RC22.1
See docs/rc219.md for private update signing and recovery.

## RC22.1
See [RGB protocol validation](rc220.md). No new physical RGB writes.

## RC22.1
See docs/rc221.md for peripheral audit and local validation.

## RC22.2
Read-only NVIDIA cooling telemetry and custom curve simulation. See docs/rc222.md.

## RC22.3
Read-only hardware compatibility inventory and JSON export. See docs/rc223.md.

## RC22.4
See [workload optimization](rc224.md).

## RC22.7
See docs/rc225.md and Test-Release.cmd for release checks. Stable status requires manual validation.

See docs/rc226.md for optional production audio bundling.

## RC22.7
See [VB-Audio setup](rc227.md).

## RC22.9
See [Startup & Background](rc228.md).

RC22.9: opt-in crash recovery; see docs/rc229.md.


## RC22.9.1 dedicated GitHub update source

The app checks releases exclusively from [Bendemen-Studios/BDM-PC-Control-Hub](https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases). Both the GitHub Releases URL and API URL were migrated from the former Audio-Mixer repository. See [migration/publishing instructions](rc2291-github-migration.md). Upload signed Windows installer and release manifest to a matching prerelease; a source push alone does not provide app updates.

## RC23.0 — Automatic Update & Release Pipeline

See [RC23.0 release notes and signing workflow](rc230.md). Source changes are maintained on GitHub main. The Windows build workflow produces an unsigned preview artifact; only a verified signed release with its manifest is eligible for the updater. The Windows signing machine can publish with `Publish-Signed-Release.ps1`. No private key belongs in GitHub.

## RC23.1
Automatic application routing and local GitHub release signing: [documentation](rc231.md).

## RC23.2
White lighting correction: [documentation](rc232.md).

### RC23.3
Compact device model cards, expandable diagnostics and shorter UI labels. See [release notes](rc233.md).

### RC23.4
GitHub-hosted signed release workflow, gated by successful tests and configured signing credentials. See [cloud release setup](rc234.md).

### RC23.5
Optional free private cloud signing and one-time owner setup. See [documentation](rc235.md).

### RC23.6
Controller Center preview, optional Xbox 360 / DualShock 4 emulation and noninteractive cloud signing fix. See [RC23.6](rc236.md).


### RC23.7
Optional HidHide integration: automatically selected when the existing official CLI is detected; exact verified physical gaming device only. Session restore and crash recovery. See [RC23.7](rc237.md).

### RC23.8
Experimental PS5, PS4, Xbox Series, Xbox 360 and Switch Pro output via HIDMaestro USB/IP; existing ViGEmBus paths retained. See [RC23.8](rc238.md).

### RC23.9
HIDMaestro primary with same-persona ViGEmBus startup fallback for Xbox 360/PS4. Explicit SDL Steam/Stadia input drivers and identification. See [RC23.9](rc239.md).

### RC24.0
Cooling hardware scan, temporary case-fan boost and opt-in administrator launch. See [RC24.0](rc240.md).

### RC24.1
Mandatory elevation, live case-fan curves, direct Nollie USB lighting and Windows display LCD dashboard. See [RC24.1](rc241.md). No OpenRGB dependency.

## RC24.2
Native Thermaltake and Lian Li USB fan adapters, Sakura monochrome RGB, LCD detection and JPEG export. See [RC24.2](rc242.md) for model and safety limits.

## RC24.3

Animated desktop wallpaper, direct Sakura lighting and GPU/case automatic cooling: [release notes](rc243.md).

## RC24.4

Wallpaper profiles, Sakura vortex, scoped auto cooling and direct multi-device white/off: [release notes](rc244.md).

- [RC24.5 — LCD media and RGB apply](rc245.md)

- [RC24.6 — Native RGB and lighting controls](rc246.md)
- [RC24.7 — Native RGB Expansion](rc247.md)
- [RC24.8 — Universal RGB Engine](rc248.md)

- RC25.0 — [Unified RGB Studio](rc250.md): central backend controls, saved device targets and Sakura Gold.

- RC25.0.1 — [Automatic routing Gaming fallback](rc2501.md).

- RC25.0.2 — [Startup services](rc2502.md).

- RC25.0.3 — [Wallpaper and instant settings](rc2503.md).

- RC25.0.4 — [Sakura Gold & Screensaver Blackout](rc2504.md).

- RC25.0.5 — [Screensaver & Session Reliability](rc2505.md).
