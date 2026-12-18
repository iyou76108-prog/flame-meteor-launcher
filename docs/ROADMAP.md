# Development roadmap

## Milestone 1 — Desktop shell
- [x] WPF project scaffold
- [x] Dark Flame Meteor theme
- [x] Home, versions, mods, account, and settings navigation
- [x] Pin Minecraft 1.21.11 and the supplied mod profile
- [ ] Iterate on the visual design with user feedback

## Milestone 2 — Managed modpack
- [ ] Read and validate config/modpack.json
- [ ] Verify local JAR SHA-256 hashes
- [ ] Create a dedicated Flame Meteor game directory
- [ ] Restore required mods if missing or modified
- [ ] Keep optional third-party mods separate from mandatory mods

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
