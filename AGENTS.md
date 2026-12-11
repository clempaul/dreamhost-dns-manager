# Project notes for coding agents

## Application

- This is a Windows Forms application targeting .NET Framework 4.8. The solution uses legacy non-SDK `.csproj` files; edit the project file when adding or removing source files.
- DreamHost DNS access is implemented in `DNS Manager/Utilities.cs` against `https://api.dreamhost.com/v1/`. Authenticate with a Bearer API key and JSON. DNS list/add/update/delete requests are scoped to one configured domain.
- DNS mutations can return a `taskId`. Poll `GET /v1/tasks/{taskId}` until a terminal status; do this on a worker thread and keep progress/status updates available to the UI. Do not block the UI thread while waiting.
- Domains are user-managed in Settings because the API is queried per domain. User settings are stored by .NET's user-scoped application settings mechanism, not in the application install directory.
- In the records grid there is one selection checkbox column. Editable records get a checkbox; protected records show a blank cell. Keep the model's `editable` property available for edit/delete validation, but do not expose it as a second checkbox column.
- `DNS Manager/app.manifest` enables DPI awareness. Preserve the manifest reference in the project when editing startup/build settings.

## Installer and versioning

- The installer is Microsoft's Visual Studio Installer Projects Setup Project (`DNS Manager Installer/DNS Manager Installer.vdproj`), not WiX. Building it requires Visual Studio with the Installer Projects extension; the MSI cannot be built in a Linux environment.
- The MSI targets .NET Framework 4.8. Keep the bootstrapper prerequisite and MSI launch condition aligned at 4.8 in both Debug and Release configurations.
- Keep the install scope consistent with the legacy WiX package. The current setup project uses per-user registration (`InstallAllUsers = FALSE`) and an elevated bootstrapper because the legacy package left scope unspecified while using a system install directory and current-user registration. Changing scope can make Windows Installer register the same product separately and show duplicate entries.
- Keep the existing UpgradeCode `{09F50B1C-528F-4813-80C8-790A70B0E86B}` and `RemovePreviousVersions = TRUE`. For each new MSI release, increase the MSI `ProductVersion` and use a new `ProductCode`; generate a new `PackageCode` for each distinct MSI package.
- Windows Installer uses only three version fields. The app assembly version is four-part (`1.2.0.0`), while the MSI and Installed apps display the corresponding three-part version (`1.2.0`). The fourth assembly-version field is not represented in MSI ProductVersion.
- The Start Menu and ARP icons both use `DNS Manager/Dreamhost.ico`. The installer UI uses Visual Studio's built-in welcome, folder, confirmation, progress, and completion dialogs; preserve the `UserInterface` resources and sequences.

## Verification

- Do not run tests or builds unless requested. When installer verification is requested, build the solution in Visual Studio on Windows with the Installer Projects extension installed, then check both a fresh install and a major upgrade over the prior MSI.
