# RC22.9.1 - dedicated GitHub updates and source repository

Updater repository: `Bendemen-Studios/BDM-PC-Control-Hub` (replaces `Bendemen-Studios/Audio-Mixer`).

- Source repository: https://github.com/Bendemen-Studios/BDM-PC-Control-Hub
- Releases page: https://github.com/Bendemen-Studios/BDM-PC-Control-Hub/releases
- Update API: https://api.github.com/repos/Bendemen-Studios/BDM-PC-Control-Hub/releases?per_page=100
- App version: `1.0.0-rc.22.9.1`; initial prerelease tag: `v1.0.0-rc.22.9.1`.
- Expected release assets: `BDM-PC-Control-Hub-Setup.exe` and `release-manifest.json`.
- The update check requires a release *newer* than the installed app and skips untrusted/driver-included installers.
- Generate the signing pin and a properly trusted local update certificate on the Windows signing machine before building. Keep the private key local. Do not copy private keys into GitHub.
- Source push is separate from signed installer publication. `Publish-to-GitHub.ps1` can push once when the remote main branch is empty; it never creates releases and refuses non-empty remote main to avoid overwrites.
- Building an installer, signing it, publishing release assets, and Windows runtime validation remain to be done on Windows. Do not enable automatic update installation or silent privilege elevation by default.
