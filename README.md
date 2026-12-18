# Flame Meteor Launcher

An independent Windows launcher for Minecraft Java Edition, designed around a dedicated Fabric profile with Meteor Client.

## Current target profile

- Minecraft: **1.21.11**
- Java: **21 or newer**
- Fabric Loader: **0.18.2 or newer** (Meteor Client requires this)
- Always-on mods: **Meteor Client**, **Fabric API**, **Baritone**

The exact mod versions, licenses, and SHA-256 digests are recorded in [config/modpack.json](config/modpack.json). The digests were calculated from the three JAR files supplied for this project.

## What is implemented

- Dark Flame Meteor WPF dashboard and sidebar navigation.
- Home, Versions, Mods, Account, and Settings pages.
- Pinned Minecraft/Fabric modpack metadata.
- Required-mod installer/repair service with SHA-256 verification.
- Windows GitHub Actions build workflow.

The actual Minecraft installation, Microsoft sign-in, and game process launch are not implemented yet. The Play button is still a clearly marked placeholder.

## Local development

Requirements:
- Windows 10/11 x64
- Visual Studio 2026 with **.NET desktop development**, or .NET 10 SDK

1. Clone this repository.
2. Create the local folder `assets/mods/` if it does not exist.
3. Put these exact files in that folder:
   - `meteor-client-1.21.11-82.jar`
   - `fabric-api-0.141.6-1.21.11.jar`
   - `baritone-api-fabric-1.15.0-4-g67ba6869.jar`
4. Open `src/FlameMeteorLauncher.App/FlameMeteorLauncher.App.csproj` in Visual Studio and press **F5**.

Or build with PowerShell:

```powershell
dotnet build .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj --configuration Release
```

The project file copies `config/modpack.json` and any local JARs under `assets/mods/` into the build output. In the app, open **Моды** and press **ПРОВЕРИТЬ / ВОССТАНОВИТЬ МОДЫ**. Validated required mods are copied into:

```
%AppData%\\.minecraft\\flame-meteor\\mods
```

If a JAR is absent or its SHA-256 does not match the pinned config, the operation stops with an explanation instead of silently installing an unknown file.

## Project structure

- `src/FlameMeteorLauncher.App` — WPF desktop application
- `src/FlameMeteorLauncher.App/Services` — mod verification and provisioning
- `config/modpack.json` — pinned game and mod profile
- `assets/mods` — local, untracked mod JARs for development
- `docs/ROADMAP.md` — development milestones

## Legal and distribution notes

This is an independent project and is not affiliated with Mojang or Microsoft. Minecraft is not included; users must own Minecraft Java Edition and sign in with a valid Microsoft account before the future game-launch feature is used.

Meteor Client, Fabric API, and Baritone remain separate third-party projects under their respective licenses. This public repository intentionally does not commit their JAR files. Their names and trademarks belong to their owners.
