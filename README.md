# Authenticator

A two-factor authentication (2FA) app for Windows. It generates one-time codes on your desktop and keeps the secret keys in an encrypted vault on your computer.

It works offline: there is no account, no cloud sync and no network code. It is a single executable with no third-party dependencies.

## Features

- **Time-based and counter-based codes:** TOTP (RFC 6238) and HOTP (RFC 4226) with SHA-1, SHA-256 or SHA-512 and 6 to 8 digits.
- **QR codes without a phone:** scan one directly from the screen, or read it from an image file or the clipboard.
- **Import from Google Authenticator:** reads the QR codes shown by *Transfer accounts*, including exports that span several codes.
- **Encrypted backups:** move your accounts to another computer with a password-protected file.
- **PIN unlock (optional):** enter the master password once per Windows session, then use a 4 to 6 digit PIN.
- **Automatic lock:** after inactivity, and when Windows is locked or goes to sleep.
- **Clipboard protection:** copied codes stay out of the clipboard history and cloud clipboard, and are cleared after 30 seconds.
- **Screen capture protection:** the main window is hidden from screenshots and screen sharing.

## Screenshots

| Accounts | Add account | Settings |
| :---: | :---: | :---: |
| <img src="Screenshots/006.png" width="260" alt="Account list with the current codes and a countdown for each account"> | <img src="Screenshots/004.png" width="260" alt="Form for adding an account from a QR code or a secret key"> | <img src="Screenshots/005.png" width="260" alt="Settings for automatic lock, clipboard, PIN, import and export"> |

| First start | PIN unlock | Empty vault |
| :---: | :---: | :---: |
| <img src="Screenshots/001.png" width="260" alt="Welcome screen for choosing a master password and an optional PIN"> | <img src="Screenshots/002.png" width="260" alt="Unlock screen asking for a 6-digit PIN"> | <img src="Screenshots/003.png" width="260" alt="Empty account list with buttons to add or import accounts"> |

## Requirements

- Windows 10 or 11, 64-bit
- .NET Framework 4.8 (included in Windows 10 version 1903 and later)

Screen capture protection hides the window completely from Windows 10 version 2004. Earlier versions show a black area instead. Wine is not supported.

## Getting started

1. Start `Authenticator.exe` and choose a master password of at least 8 characters. You can also set a PIN.
2. Select **Add account**, then scan a QR code or enter the secret key by hand.
3. Click an account to copy its code.
4. Open **Settings > Export accounts** and save an encrypted backup somewhere safe.

> [!IMPORTANT]
> The master password cannot be recovered, and the vault only opens with the Windows account that created it. Copying the vault file to another computer does not work. Export an encrypted backup before you reinstall Windows or change computers.

### Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+N` | Add an account |
| `Ctrl+F` | Search |
| `Enter` or `Ctrl+C` | Copy the code of the selected account |
| `Delete` | Delete the selected account |
| `Ctrl+L` | Lock the vault |

## Import and export

| Format | Import | Export |
| --- | :---: | :---: |
| Encrypted backup (`.authbackup`) | ✓ | ✓ |
| Text file with `otpauth://` links, one per line | ✓ | ✓ |
| Google Authenticator transfer (`otpauth-migration://`) | ✓ | |
| QR code image (PNG, JPEG, BMP, GIF, TIFF) | ✓ | |

Accounts that already exist are skipped during an import. Every export requires the master password.

> [!WARNING]
> A text export is **not encrypted**. Anyone who can read the file can generate your codes, so delete it as soon as you have imported it elsewhere.

## Security

### Encryption

| | Vault | Backup |
| --- | --- | --- |
| Key derivation | Argon2id (128 MiB, 3 passes, 4 lanes) | Argon2id (128 MiB, 3 passes, 4 lanes) |
| Encryption | AES-256-CBC | AES-256-CBC |
| Authentication | HMAC-SHA256 (encrypt-then-MAC) | HMAC-SHA256 (encrypt-then-MAC) |
| Bound to | Master password and Windows account (DPAPI) | Backup password only |
| Minimum password length | 8 characters | 12 characters |

The vault key depends on a random secret protected by the Windows Data Protection API, so a stolen vault file cannot be attacked with password guesses alone.

### PIN

With a PIN, the vault key is kept in the Windows Credential Manager until you sign out or restart. It is encrypted with a key derived from the PIN (Argon2id with 256 MiB). After three incorrect attempts, the master password is required again.

A PIN has few possible values, and other programs running under your Windows account could read this record and try them all. The PIN protects against casual access to your computer, not against malware. For the strongest protection, do not set one.

### Limitations

- No authenticator app can protect an unlocked vault from malware running under your Windows account.
- Argon2id (RFC 9106) and BLAKE2b (RFC 7693) are implemented in this repository because .NET Framework does not include them. AES, HMAC and random numbers come from .NET Framework.
- Keeping the password and the codes on the same computer is less secure than using a separate device.

### Where data is stored

| Data | Location |
| --- | --- |
| Vault, including the security settings | `%APPDATA%\Authenticator\vault.dat` |
| *Always on top* preference | `HKEY_CURRENT_USER\Software\Authenticator` |
| PIN-protected key, until you sign out | Windows Credential Manager |

## Building from source

You need Visual Studio with the **.NET desktop development** workload and the .NET Framework 4.8 targeting pack. The solution uses the `.slnx` format, so the Visual Studio version has to support it. There are no NuGet packages to restore.

Open `Authenticator.slnx`, select **Release | x64** and build, or run this in a Developer PowerShell:

```powershell
msbuild Authenticator.slnx /p:Configuration=Release /p:Platform=x64
```

The result is `bin\x64\Release\Authenticator.exe`.

Debug builds turn off screen capture protection and the Wine warning. Use a Release build for your real accounts.

### Project structure

| Folder | Content |
| --- | --- |
| `Controls` | Reusable WPF controls |
| `Cryptography` | Argon2id, BLAKE2b and the encrypted file format |
| `Helpers` | Clipboard, password and PIN rules, Windows integration |
| `Otp` | Code generation, Base32 and `otpauth://` links |
| `Qr` | QR code detection and decoding, screen capture |
| `Storage` | Vault, settings and PIN record |
| `Themes` | Styles |
| `Transfer` | Import and export |
| `Views` | Screens of the application |
