# Windows validation (disposable VM first)
1. Install compatible Visual Studio, SDK, WDK and .NET 10 SDK. Run build.ps1 and driver/build-driver.ps1; retain build logs.
2. Verify signed package and install only in a disposable test VM using the existing installer. Do not disable security controls.
3. Confirm six BDM render endpoints in mmsys.cpl. Test each independently with low output volume. Confirm Music remains audible when Media is muted.
4. Exercise repeated start/stop, device removal, output switching, mute, and emergency stop. Confirm old callbacks cannot stop a new session.
5. Record CPU, memory, glitches and measured loopback latency at each buffer setting. Do not infer latency from requested buffer size.
6. Verify uninstall and reboot. Native surround, high sample rates and measured HRTF require separate verification.
