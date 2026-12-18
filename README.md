# Flame Meteor Launcher

A custom Windows launcher for Minecraft Java Edition with a pinned Fabric + Meteor Client profile.

## Current target profile

- Minecraft: **1.21.11**
- Java: **21 or newer**
- Fabric Loader: **0.18.2 or newer** (required by the supplied Meteor Client JAR)
- Always-on mods: Meteor Client, Fabric API, Baritone

The mod versions and SHA-256 hashes are recorded in [config/modpack.json](config/modpack.json). The supplied JARs are not committed to this public repository; place your local copies under `assets/mods/` as described in [assets/mods/README.md](assets/mods/README.md). The launcher will be developed to verify and provision these pinned files into its managed game profile.

## Development

Requirements:
- Windows 10/11 x64
- Visual Studio 2026 with **.NET desktop development**, or .NET 10 SDK
- .NET 10 Windows Desktop Runtime / SDK

Open `src/FlameMeteorLauncher.App/FlameMeteorLauncher.App.csproj` in Visual Studio and press **F5**.

Or from PowerShell:

```powershell
dotnet run --project .\src\FlameMeteorLauncher.App\FlameMeteorLauncher.App.csproj
```

## Current status

The first milestone is the desktop shell and navigation. Minecraft authentication, version installation, Fabric provisioning, mod verification, and the actual game launch are planned next. The Play button is intentionally a placeholder until those systems are implemented.

## Project structure

- `src/FlameMeteorLauncher.App` — WPF desktop application
- `config/modpack.json` — pinned game and mod profile
- `assets/mods` — local, untracked mod JARs for development
- `docs/ROADMAP.md` — development milestones

## Legal and distribution notes

Minecraft is not included. Users must own and sign in with a valid Minecraft Java Edition account. This is an independent project and is not affiliated with Mojang or Microsoft. Meteor Client, Fabric API, and Baritone remain separate third-party projects under their respective licenses; their names and trademarks belong to their owners.
