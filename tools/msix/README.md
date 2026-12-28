# Releasing the Windows installer

The installer is optional. The release workflow builds, signs and uploads it only for stable tags and only when the repository variables `SIGNPATH_RELEASE_SIGNING` and `MSIX_PUBLISHER` are set. Otherwise it skips the installer and still publishes the ZIP and Chocolatey packages. Set `MSIX_PUBLISHER` last, once the rest of the signing setup below is complete, because an incomplete setup fails the release. After the first release with an installer, keep signing enabled: installed copies look for the update feed in the latest stable release.

Stable three-part version tags on commits reachable from `main` produce a draft GitHub release. The packaging step uses the same .NET Framework build as the ZIP. For example, tag `6.2.1` produces the signed `ServiceBusExplorer-6.2.1.msix` when signing is configured, with Windows package version `6.2.1.0`. Each component must fit in an unsigned 16-bit integer. Publish releases in increasing version order for in-place upgrades.

## Configure signing once

1. Set up [signing with SignPath](../signing/README.md) and wait until the release certificate is active.
2. Copy the full subject of the release certificate into the GitHub Actions repository variable `MSIX_PUBLISHER`. Windows only installs the package if the two match. Keep the subject and the manifest's package name stable for upgrades.
3. Restrict who can create release tags with a GitHub tag ruleset.

## Publish a stable version

Push the version tag, approve the signing request in SignPath and wait for **Handle tag**. Signing, timestamping and signature verification must succeed before the workflow stages the installer and feed. Publish the draft as the latest stable release. Mark preview releases as prereleases so the stable feed continues to resolve.

Users who install through the feed check `releases/latest/download/ServiceBusExplorer.appinstaller` on launch. Its package URL points to the specific release tag. The MSIX alone supports manual upgrades. [Microsoft App Installer documentation](https://learn.microsoft.com/windows/msix/app-installer/app-installer-file-overview)

For an organization-specific installer with custom inspectors or generators, put the trusted DLLs beside `ServiceBusExplorer.exe` in a copy of the Release output and register their types in that copy's `ServiceBusExplorer.exe.config`. Pass the copy as `-PayloadDirectory` to `New-Installer.ps1`, sign the resulting package with your organization's identity and distribute it from your own release feed. Include the add-ins in each subsequent package. Users who install upstream binaries can use the ZIP for editable add-ins.

## Test an upgrade

On a fresh, disposable Windows desktop or runner with the Windows SDK, build the application in Release mode. In an elevated Windows PowerShell session run the following from the repository root. Supply a new results directory. The test trusts a temporary certificate for the test machine, installs two package versions, and checks a saved namespace, checkpoint, message body, relay body, and message property across the upgrade. The packaged probes use distinct working directories to verify that the saved XML files use per-user storage. It removes the test installation and certificate on exit.

```powershell
./tools/msix/tests/Test-Upgrade.ps1 -PayloadDirectory src/ServiceBusExplorer/bin/Release -TestDirectory "$PWD/msix-test"
```

For the first production release, install through the published feed on a clean Windows desktop, open the app from Start and save a test connection. After the next release, relaunch the app, confirm Windows reports the higher package version and reopen the saved connection.
