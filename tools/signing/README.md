# Signing releases with SignPath

Free code signing is provided by [SignPath.io](https://about.signpath.io), with a certificate by the [SignPath Foundation](https://signpath.org). The private key stays at SignPath. The workflow sends it the files, and SignPath checks that GitHub Actions built them from this repository.

Signed files:

- `ServiceBusExplorer.exe` and the `ServiceBusExplorer.*.dll` libraries, which go into the ZIP and the Chocolatey package.
- The optional Windows installer (`.msix`) and the same files inside it.

Third-party libraries are shipped as their authors published them. The terms of the SignPath Foundation don't allow signing them with this certificate.

## Configure SignPath once

In the SignPath project:

1. Set the repository URL to `https://github.com/paolosalvatori/ServiceBusExplorer`.
2. Add the predefined trusted build system **GitHub.com** to the organization and link it to the project.
3. Use the content of [`default.xml`](../../.signpath/artifact-configurations/default.xml) as the default artifact configuration. SignPath doesn't read the file from the repository, so upload it again after every change.
4. Make the CI user a submitter of `test-signing` and `release-signing`, and add the maintainers who approve releases as approvers of `release-signing`.

Install the [SignPath GitHub App](https://github.com/apps/signpath) and give it access to this repository only. Without it, SignPath rejects every request with `Failed to retrieve GitHub App token`.

In the GitHub repository, under **Settings > Secrets and variables > Actions**:

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `SIGNPATH_API_TOKEN` | API token of the SignPath CI user |
| Variable | `SIGNPATH_ORGANIZATION_ID` | SignPath organization ID |
| Variable | `SIGNPATH_TEST_PUBLISHER` | Subject of the test certificate. Optional: without it, the test skips the Windows installer |
| Variable | `SIGNPATH_RELEASE_SIGNING` | `true` to sign releases. Set it only when the release certificate is active |
| Variable | `MSIX_PUBLISHER` | Subject of the release certificate. Optional: see [the installer guide](../msix/README.md) |

## Test the setup

Run the **Test signing** workflow from the Actions tab. It builds the application, signs it with the `test-signing` policy, checks every signature and lists the result in the run summary. It doesn't publish anything. Windows doesn't trust the test certificate, so the expected status is `UnknownError`.

## Sign a release

While `SIGNPATH_RELEASE_SIGNING` isn't `true`, releases are published unsigned. When it is `true`:

1. Push the version tag. The workflow builds the application and sends the signing request.
2. An approver checks the request and approves it in SignPath. The workflow waits up to four hours.
3. The workflow verifies the signatures and timestamps, then creates the packages, the draft release and the Chocolatey submission.

If the request is denied or not approved in time, the workflow stops before it publishes anything. Use **Re-run failed jobs** to send a new request.
