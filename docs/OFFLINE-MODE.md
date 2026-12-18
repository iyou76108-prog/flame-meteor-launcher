# Local nickname / offline mode

Flame Meteor supports two separate session types:

- **Microsoft**: authenticates through Microsoft and Minecraft Services. Use this for servers configured with `online-mode=true`.
- **Local nickname**: stores a nickname locally, calculates the standard Java offline UUID (`OfflinePlayer:<name>`), and launches with `userType=legacy`. No Microsoft sign-in or token request is made in this mode.

The local profile is suitable for single-player and for servers whose administrators intentionally set `online-mode=false`. A local nickname does not prove ownership of an account. Offline-mode servers cannot verify player identity, and another player may impersonate the same nickname. Use only servers whose owners explicitly allow this mode and secure access with server-side controls.

A local profile is not an authentication bypass for servers using `online-mode=true`; those servers require a valid Microsoft-authenticated Minecraft account.
