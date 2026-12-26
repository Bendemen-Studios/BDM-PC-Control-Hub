# RC16.4 installer

Build-Installer.cmd builds the self-contained x64 application installer using .NET 10 and Inno Setup 6. The installer does not install a driver or change boot/security settings. Existing application identity and installation directory are retained for upgrades. App uninstall does not remove drivers or user profiles.

Build-BDM.cmd remains the separate Hyper-V test package workflow. Never install that test driver on a production PC.

The optional driver/install-production.ps1 is a preview workflow for a separately obtained Microsoft-signed package. It defaults to verification only. Supply Package, SignTool and DevCon paths. Installation requires explicit -Install, administrator privileges, Secure Boot, running memory integrity and confirmation. Existing BDM devices are refused; migration and rollback are not automated. Boot settings with explicit integrity overrides are conservatively refused. Do not use this workflow until Windows validation and Microsoft signing are complete.

No signed production driver or compiled setup is included in this source archive. Windows compilation and installer testing remain required.
