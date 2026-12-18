# Local mod JARs

Place the three supplied JAR files here for local development:

- `meteor-client-1.21.11-82.jar`
- `fabric-api-0.141.6-1.21.11.jar`
- `baritone-api-fabric-1.15.0-4-g67ba6869.jar`

They are deliberately excluded from Git by `.gitignore` so third-party binaries are not accidentally redistributed from this public repository.

The pinned SHA-256 values are in `config/modpack.json`. The launcher will verify each file before copying it into its managed Minecraft `mods` folder.
