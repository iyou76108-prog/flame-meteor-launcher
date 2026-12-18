# Microsoft sign-in setup

Flame Meteor uses MSAL's OAuth 2.0 Device Code Flow for a desktop public client.

## Create the app registration

1. Open the [Microsoft Entra admin center](https://entra.microsoft.com/).
2. Go to **Identity → Applications → App registrations → New registration**.
3. Give it a name such as **Flame Meteor Launcher**.
4. Under supported account types, choose the option that allows **Personal Microsoft accounts** (or accounts in any organizational directory and personal Microsoft accounts).
5. Create the registration and copy its **Application (client) ID**.
6. Open **Authentication** for the app registration.
7. Enable **Allow public client flows** (sometimes shown as **Treat application as a public client**).
8. Save the changes.

## Enter the Client ID

1. Start Flame Meteor Launcher.
2. Open **Настройки**.
3. Paste the Application (client) ID into **MICROSOFT CLIENT ID**.
4. Press **СОХРАНИТЬ НАСТРОЙКИ**.
5. Open **Аккаунт** and press **ВОЙТИ ЧЕРЕЗ MICROSOFT**.
6. Follow the link and one-time code shown by the launcher at https://microsoft.com/devicelogin.

The user enters their password only on Microsoft's sign-in page. The launcher does not request the Microsoft password and does not need a Client Secret. MSAL stores its token cache encrypted with Windows DPAPI for the current Windows user. The launcher uses silent token acquisition on the next sign-in; the **ВЫЙТИ ИЗ АККАУНТА** button clears the local encrypted cache.

## Important

- Use an application registration that you own or are authorized to use.
- Do not put a Client Secret, password, access token, refresh token, or other credential into GitHub.
- The Minecraft account must own Minecraft: Java Edition and have a working Xbox profile.
- The launcher verifies Minecraft entitlements through Minecraft Services before enabling the game session.

References:
- [MSAL.NET Device Code Flow](https://learn.microsoft.com/en-us/entra/msal/dotnet/acquiring-tokens/desktop-mobile/device-code-flow)
- [Public and confidential client applications](https://learn.microsoft.com/en-us/entra/identity-platform/msal-client-applications)
