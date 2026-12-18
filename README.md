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
- Local launcher settings for game directory, memory, and Microsoft Client ID.
- Microsoft Device Code sign-in through MSAL, Xbox Live, XSTS, and Minecraft Services.
- Minecraft entitlement/profile checks before a user session is accepted.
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
2. Extract the supplied FlameMeteor-local-mods.zip into the repository root. It contains:
   - assets/mods/meteor-client-1.21.11-82.jar
   - assets/mods/fabric-api-0.141.6-1.21.11.jar
   - assets/mods/baritone-api-fabric-1.15.0-4-g67ba6869.jar
3. Open src/FlameMeteorLauncher.App/FlameMeteorLauncher.App.csproj and press **F5**, or run:

~~~powershell
dotnet run --project .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj
~~~

4. Follow docs/MICROSOFT-APP-SETUP.md and save your Application (client) ID in **Настройки**.
5. Sign in from **Аккаунт**.
6. Open **Версии** and press **СКАЧАТЬ / ВОССТАНОВИТЬ ИГРУ**.
7. Open **Моды** and verify that the three required JARs are installed.
8. Press **ИГРАТЬ**.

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
dotnet publish .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true --output .\publish
~~~

A push to main triggers GitHub Actions and publishes a self-contained Windows ZIP plus an Inno Setup installer EXE as build artifacts. To publish an update, create and push a tag such as v0.2.0; the workflow creates a GitHub Release with both packages. The in-app updater downloads the ZIP asset, replaces application files after the launcher closes, and restarts the app.

## Third-party JAR files

The mod JARs are intentionally excluded from Git by .gitignore to avoid accidentally redistributing third-party binaries from this public repository. Keep the supplied archive locally and extract it under the repository root before building a player-ready local package. A CI artifact built from the public repository alone does not include those three JARs until a distributable mod asset source is configured.

Third-party mods remain under their respective licenses:
- Meteor Client — GPL-3.0
- Fabric API — Apache-2.0
- Baritone — LGPL-3.0

This is an independent project and is not affiliated with Mojang or Microsoft. Minecraft is not included; users must own Minecraft Java Edition and sign in with a valid Microsoft account.
