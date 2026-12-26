# RC16.1 production readiness
This is source only. The existing app installer remains app-only; it cannot silently install a test driver. No boot settings or certificate stores are changed by the new verification script.

1. Build-BDM.cmd creates the test package on the Windows WDK build machine. Use only a disposable Hyper-V guest with a checkpoint. Verify all six endpoints, concurrent streams, format negotiation, suspend/resume, reboot, uninstall and rollback. Record crashes and fix them before release.
2. Prepare a Release x64 WDK package, validate INF and catalog, remove sample-only components where appropriate. This step is not automated here. Run applicable HLK audio and HVCI tests on Windows 11 with Secure Boot and Memory Integrity enabled.
3. Enroll Bendemen in Microsoft Hardware Developer Program and submit the production package through Partner Center using the applicable signing route. Do not redistribute a test-signed package as production.
4. Verify the returned base package on a Windows build machine: `powershell -NoProfile -File driver/verify-production.ps1 -Package C:\BDM\Signed -SignTool C:\Path\To\signtool.exe`. This checks the base catalog and three required files, not extension/APO packages. It deliberately refuses non-Microsoft signers. Do not modify returned files.
5. Only after independent runtime validation, implement and test the production root-device installer, rollback, update and removal. No production installation is enabled in RC16.1.

The existing VM installer is still experimental. The manifest now identifies the current source release rather than RC13.17. No claim of successful Windows compilation, Microsoft signing, or physical hardware testing is made.
