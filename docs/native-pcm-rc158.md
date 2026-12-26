# RC15.8 VM validation

Separate PCM-only host/loopback format lists and WaveRT pin descriptors per BDM endpoint. Default and raw mode propose stereo 48 kHz 16-bit. No encoded DTS/Dolby formats advertised on streaming pins. Existing HDMI topology and stream implementation retained; this does not establish working loopback or DTS Headphone:X. Output mixer remains stereo; surround input is downmixed, and multichannel processing uses 48 kHz internally.

1. Snapshot disposable VM. Keep existing host driver unchanged.
2. Build using existing Build-BDM.cmd and matching WDK. Stop on any error.
3. Install only in VM using existing test installer. Verify six endpoint names and inspect formats in Windows Sound settings and BDM diagnostics.
4. Test stereo 48 kHz first, then each advertised rate and channel mask, loopback and simultaneous playback. Test suspend/resume and uninstall. Roll back snapshot on failure.
5. Do not deploy on host until kernel and audio validation passes.

No Windows build or hardware validation performed. Range descriptors are bounds; exact format list is authoritative. Existing topology and stream constraints may reject formats. No new signed binaries included.
