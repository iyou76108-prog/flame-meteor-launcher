# Development roadmap

## Milestone 1 — Desktop shell
- [x] WPF project scaffold
- [x] Dark Flame Meteor dashboard and navigation
- [x] Home, Versions, Mods, Account, and Settings pages
- [ ] Continue UI iterations based on owner feedback

## Milestone 2 — Managed modpack
- [x] Pin exact uploaded mod metadata and SHA-256 digests
- [x] Verify local mod JAR files
- [x] Import the provided mod archive safely and verify all SHA-256 digests
- [x] Copy/repair required mods into a dedicated game profile
- [ ] Configure an official remote mod asset source for unattended mod provisioning
- [ ] Add safe mod update mechanism

## Milestone 3 — Minecraft installation
- [x] Read Mojang's official version manifest
- [x] Download the Minecraft client JAR
- [x] Download libraries and Windows native libraries
- [x] Download asset index and asset objects with SHA-1 verification
- [x] Detect or provision Eclipse Temurin Java 21
- [x] Install compatible Fabric Loader through its headless installer
- [ ] Exercise the full installation against a clean Windows machine

## Milestone 4 — Account and launch
- [x] Microsoft Device Code sign-in scaffold using MSAL
- [x] Xbox Live / XSTS / Minecraft Services exchange
- [x] Check Minecraft entitlement and player profile
- [x] Build JVM and game arguments from version metadata
- [x] Launch Minecraft process and write stdout/stderr log
- [ ] Validate an end-to-end launch with a real Microsoft account and clean installation
- [x] Persist MSAL token cache encrypted with Windows DPAPI

## Milestone 5 — Settings and release
- [x] Memory and game-directory settings
- [x] Windows self-contained publish workflow
- [x] Latest-release check and update helper
- [x] GitHub Release workflow for version tags
- [x] Add Inno Setup installer and uninstaller
- [ ] Sign Windows binaries
- [ ] Publish first tagged release and test in-app update end-to-end
