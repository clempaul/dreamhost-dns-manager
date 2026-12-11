# DreamHost DNS Manager

DreamHost DNS Manager provides a Windows application for managing DNS records
through the DreamHost API.

Create a new API key with DNS read and write permissions in the
[DreamHost API Keys panel](https://panel.dreamhost.com/?tree=api.dashboard). Legacy
API keys are not compatible with the current API. In Settings, enter the new
key and list the DNS domains to manage, one per line. The API lists records
one domain at a time; the main window’s domain selector switches between them.

The MSI installer is a Visual Studio Setup Project (`.vdproj`). To build it,
install Microsoft's [Visual Studio Installer Projects extension](https://marketplace.visualstudio.com/items?itemName=VisualStudioClient.MicrosoftVisualStudio2022InstallerProjects)
and build the `DNS Manager Installer` project in Visual Studio. The installer
targets .NET Framework 4.8 and upgrades installations using the existing MSI
upgrade code.
