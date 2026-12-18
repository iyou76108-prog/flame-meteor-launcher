# Flame Meteor Launcher

An independent Windows launcher for Minecraft Java Edition with a dedicated Fabric profile and the three required mods supplied for this project.

## Target profile

- Minecraft Java Edition: **1.21.11**
- Java: **21+** (the launcher detects Java or provisions a local Eclipse Temurin JRE 21)
- Fabric Loader: **0.18.2+**
- Required mods: **Meteor Client 1.21.11-82**, **Fabric API 0.141.6+1.21.11**, **Baritone 1.15.0-4-g67ba6869**

All three JAR files were inspected directly. Their mod metadata and SHA-256 digests are pinned in config/modpack.json.

## Implemented

- Dark WPF desktop UI with Home, Versions, Mods, Account, and Settings sections.
- Local launcher settings for game directory, memory, optional Java 21 executable, and Microsoft Client ID.
- Microsoft Device Code sign-in through MSAL, Xbox Live, XSTS, and Minecraft Services.
- Minecraft entitlement/profile checks before a Microsoft session is accepted.
- Local nickname profile with a deterministic Minecraft offline UUID for single-player and servers explicitly configured with `online-mode=false`.
- Separate `legacy` launch arguments for local/offline profiles; no Microsoft or Minecraft authentication endpoint is called for that mode.
- Official Mojang version manifest and client download.
- Minecraft libraries, Windows native libraries, asset index and game assets download with SHA-1 verification.
- Fabric Loader selection and headless installation through Fabric Installer.
- Required mod copying/repair into a dedicated game profile with SHA-256 verification.
- JVM/game argument construction and a Java process launcher with output logging.
- GitHub latest-release checker and portable ZIP update helper.
- Windows x64 self-contained publish artifact workflow and tagged release workflow.

The Microsoft Client ID must be configured by the project owner. MSAL's token cache is stored encrypted with Windows DPAPI for the current Windows user; the launcher never writes the Microsoft password or raw tokens to disk. The Sign out action clears this local cache. The three uploaded third-party JARs are not committed to this public repository; see below.

## Local development

Requirements:
- Windows 10/11 x64
- .NET 10 SDK or Visual Studio 2026 with **.NET desktop development**

1. Clone this repository.
2. Open src/FlameMeteorLauncher.App/FlameMeteorLauncher.App.csproj and press **F5**, or run:

~~~powershell
dotnet run --project .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj
~~~

4. For Microsoft authentication, follow docs/MICROSOFT-APP-SETUP.md and save your Application (client) ID in **Настройки**. This is required for servers with `online-mode=true`.
5. Open **Аккаунт** and either sign in with Microsoft or enter a 3–16 character local nickname and press **ВОЙТИ ПО НИКУ**. The local profile works in single-player and on servers that have deliberately enabled `online-mode=false`; it cannot join online-mode servers.
6. Open **Моды** and press **ИМПОРТИРОВАТЬ ZIP С МОДАМИ**. Select the supplied FlameMeteor-local-mods.zip archive. The app copies only the three pinned filenames into its per-user data folder and validates all SHA-256 digests before replacing any existing files.
7. Press **ПРОВЕРИТЬ / ВОССТАНОВИТЬ МОДЫ**.
8. Open **Версии** and press **СКАЧАТЬ / ВОССТАНОВИТЬ ИГРУ**.
9. Press **ИГРАТЬ**.

The dedicated game profile is stored under:

~~~text
%AppData%\.minecraft\flame-meteor
~~~

Logs are written to:

~~~text
%AppData%\FlameMeteorLauncher\logs\minecraft-latest.log
~~~

## Building a portable Windows app

~~~powershell
dotnet publish .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true --output .\publish
~~~

A push to main triggers GitHub Actions and publishes a self-contained Windows ZIP plus an Inno Setup installer EXE as build artifacts. To publish an update, create and push a tag such as v0.2.0; the workflow creates a GitHub Release with both packages. The in-app updater downloads the ZIP asset, replaces application files after the launcher closes, and restarts the app.

## Third-party JAR files

The mod JARs are intentionally excluded from Git by .gitignore to avoid accidentally redistributing third-party binaries from this public repository. Keep the supplied archive locally and extract it under the repository root before building a player-ready local package. The Windows installer and CI ZIP built from the public repository do not include those three JARs. After installing, use the in-app ZIP import button and select the mod archive; this keeps the public repository free of third-party binary redistribution.

Third-party mods remain under their respective licenses:
- Meteor Client — GPL-3.0
- Fabric API — Apache-2.0
- Baritone — LGPL-3.0

This is an independent project and is not affiliated with Mojang or Microsoft. Minecraft game files are downloaded from official Mojang metadata. Microsoft authentication is required for online-mode servers. The local nickname profile is intended only for single-player and servers whose owners explicitly permit offline mode; those servers do not authenticate player identity, so usernames can be impersonated. This launcher does not bypass online-mode authentication.
