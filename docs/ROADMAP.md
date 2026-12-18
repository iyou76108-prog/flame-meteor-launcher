# Development roadmap

## Milestone 1 — Desktop shell
- [x] WPF project scaffold
- [x] Dark Flame Meteor theme and second dashboard layout iteration
- [x] Home, versions, mods, account, and settings navigation
- [x] Pin Minecraft 1.21.11 and the supplied mod profile
- [x] Add a Windows CI build workflow
- [ ] Continue UI iterations based on user feedback

## Milestone 2 — Managed modpack
- [x] Read the pinned modpack JSON
- [x] Verify local JAR SHA-256 hashes
- [x] Create a dedicated Flame Meteor game directory
- [x] Restore required mods if missing or modified
- [ ] Add a safe update mechanism for newer approved mod versions
- [ ] Add optional mods without allowing required mods to be removed

## Milestone 3 — Minecraft installation
- [ ] Read Mojang's official version manifest
- [ ] Install Minecraft 1.21.11 assets and libraries
- [ ] Install compatible Fabric Loader (minimum 0.18.2)
- [ ] Locate or provision Java 21

## Milestone 4 — Account and launch
- [ ] Microsoft account sign-in using the official device-code flow
- [ ] Validate Minecraft ownership/profile
- [ ] Build the launch classpath and arguments from official metadata
- [ ] Launch and capture game output/logs

## Milestone 5 — Release
- [ ] Settings for memory and game directory
- [ ] Error reporting and repair workflow
- [ ] Package a Windows installer / self-contained app
- [ ] Publish releases and update channel
