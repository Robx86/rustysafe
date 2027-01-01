# Rusty Safe

A password-protected drive for the files nobody else should see.

Rusty Safe is a community add-on for [rustyfiles](https://github.com/gelenmedya/rustyfiles). It also runs on its own. It creates an encrypted virtual disk, opens it as a normal drive when you type the password, and locks it again when you are done.

The encryption is Windows' own BitLocker (XTS-AES 256). Rusty Safe contains no cryptography of its own and makes no network requests.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="screenshots/readme-light.png">
  <img src="screenshots/readme-dark.png" alt="Three Rusty Safe windows: creating a vault with a custom size, saving the recovery key, and the settings in the Windows style">
</picture>

> [!WARNING]
> Rusty Safe is experimental. Keep a copy of your files somewhere else until you trust it. If you lose both the password and the recovery key, nobody can recover the files.

## What it does

- Creates a vault with any maximum size from 128 MB, typed in MB or GB. The file starts small and grows as you use it.
- Opens the vault as a drive, so any program can use the files.
- Gives you a 48-digit recovery key for when you forget the password.
- Locks by itself after 1, 5, 15, 30 or 60 minutes without keyboard or mouse input (15 by default, or never).
- Locks when the screen locks (optional), when the PC goes to sleep and when Windows shuts down.
- Never forces a lock by itself while a file is in use. It asks you to close the file, or you can choose **Lock anyway** and lose what was not saved in it.
- Looks like a Mac or a Windows 11 app, whichever you pick, in light or dark.
- Speaks English (used for any other language), Portuguese, Spanish, German and Japanese.
- Follows the theme, accent colour, font, text size and language of rustyfiles, and changes with them while it is open. You can choose another theme or language in the settings. Without rustyfiles it follows Windows. For the glass material it uses the blur of Windows instead of HyperGlass.

One vault can be open at a time.

## Requirements

- Windows 11 Pro, x64. Rusty Safe was tested on build 26100 only.
- Administrator permission to create or open a vault. Windows requires it for this kind of drive.
- .NET Framework 4, which is part of Windows 11.

## Install

If you use rustyfiles, install it from **Settings › Add-ons** once it is listed there. rustyfiles then handles updates and removal.

Otherwise, run `RustySafe-Setup.exe`, pick the language, the style and the theme, and accept the Windows permission prompt. Running a newer one updates Rusty Safe: it locks the open vault first and keeps your list. To remove it, use **Installed apps** in Windows Settings.

It installs to `C:\Program Files\Rusty Safe`, where only an administrator can replace the program. This matters because Rusty Safe asks for administrator permission when it opens a vault. The installer downloads nothing and adds no service or scheduled task. The copy from the rustyfiles store lives in your own user folder instead, as every add-on does, so other programs running as you could replace it.

The files are **not digitally signed**, so Windows shows "Unknown publisher" and SmartScreen may warn you. Compare the download with `SHA256.txt` before you run it.

## Use it

1. Open Rusty Safe and choose **Create vault**.
2. Pick a name, a maximum size and a password of at least 8 characters. Accept the Windows permission prompt.
3. Save the recovery key **outside** the vault, ideally off this PC.
4. Use the new drive like any folder.
5. Choose **Lock now** when you finish.

Windows asks for permission the first time you create or open a vault. The permission lasts until the Rusty Safe window closes. The password is required every time.

Closing the window while a vault is open keeps Rusty Safe beside the clock, unless you set it to lock and quit. Double-click its icon to bring it back, or right-click it to lock.

If you have a vault file from a backup or another PC, choose **I already have a vault** on the first screen. Once your list has a vault, the button is called **Add an existing vault**.

## What it protects, and what it does not

A locked vault protects its files from someone who has your PC, your disk or a copy of the vault file, but not your password.

It does not protect you from:

- **Programs running while the vault is open.** They can read the files, as with any other drive.
- **Traces left outside it.** Other programs may keep thumbnails, recent-file lists and temporary copies.
- **Malware on the PC.** It can record the password as you type it.
- **Losing the file.** Back up the `.vhdx` file to another disk, always with the vault **locked**.

Do not let the PC's disk fill up while a vault is open.

## Privacy, permissions and files

| | |
|---|---|
| **Network** | None. Nothing leaves the PC. |
| **Administrator rights** | Only a helper process is elevated, and only after you create or open a vault. Installing and removing also ask for permission. The window runs with normal rights. |
| **Vaults** | `%USERPROFILE%\Vaults`, one `.vhdx` file each. You can choose another folder in the settings. |
| **Settings** | `%APPDATA%\rustysafe\config.txt`, or `rustysafe\config.txt` under `RUSTYFILES_CONFIG_DIR`. It holds your settings and the paths of your vaults, never a password or key. |
| **Start-up** | Rusty Safe does not start with Windows. |

A recovery key is written to a file or the clipboard only when you choose to save or copy it. Rusty Safe does not clear the clipboard afterwards.

### Removing it

When rustyfiles removes the add-on, it runs `rustysafe.exe --uninstall`. That asks a running copy to lock the open vault and exit. Close any file from the vault first. **Your vaults and settings stay.** Delete `%APPDATA%\rustysafe` if you no longer want the settings. Delete a vault file only when you no longer need what is inside.

You do not need Rusty Safe to open a vault: double-click the `.vhdx` file and Windows asks for the password.

## How it works

`rustysafe.exe` runs as two processes:

1. **The window** shows the interface and has no special rights.
2. **The helper** is the same program, started through the Windows permission prompt. It creates, opens and locks the disk using `virtdisk.dll` and the BitLocker WMI provider.

They talk through a named pipe with a random name. Each side checks the other's process ID, and the helper also checks that the window is the same program. The password travels through that pipe and never appears on a command line.

The `rustysafe.exe` in the store ZIP is built without `Installer.cs`, so it has no code to install or remove programs. `RustySafe-Setup.exe` installs the same program built with it, so that **Installed apps** can remove it.

The disk stays attached only while the helper is alive. If the helper crashes, Windows detaches the disk and the vault needs its password again.

| File | Contents |
|---|---|
| `Engine.cs` | Creates, opens and locks the encrypted disk |
| `RustySafe.cs` | Program start, helper process and the pipe |
| `MainWindow.cs` | The window |
| `Installer.cs` | Setup and removal. Not part of the store ZIP |
| `Texts.cs` | Texts in the five languages |
| `SelfTest.cs` | Self-test for the engine |

## Build and test

Rusty Safe builds with the C# compiler that ships with Windows. There is nothing to install.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This writes `rustysafe.exe`, `RustySafe-Setup.exe`, `selftest.exe` and the x64 ZIP to `dist`.

The self-test creates a sample vault inside a folder you give it. Run it from an **administrator** PowerShell with an empty folder:

```powershell
New-Item -ItemType Directory C:\vault-test
.\dist\selftest.exe C:\vault-test
Get-Content C:\vault-test\result.txt -Encoding UTF8
```

It covers wrong and changed passwords, the recovery key, files in use, a killed process and invalid files. It also checks that a known text cannot be found inside the locked vault file.

## What has been tested

On Windows 11 Pro, build 26100, x64. Later versions renamed files, code and settings from Portuguese to English and moved one button. Since 0.2.3 the setup and removal code is no longer in the store ZIP. That code itself did not change, and installing and removing were not repeated on 0.2.3. The engine did not change either, and its self-test was last run on 0.2.1. The store, screen lock, shutdown and simulated sleep rows, and the memory figures, were measured on 0.2.0 and not repeated.

| Check | Result |
|---|---|
| Engine self-test | 23 checks passed |
| Create, lock, reopen, change password and recover through the window | Passed |
| Install, update with a vault open, and removal with `RustySafe-Setup.exe` | Passed on the PC above |
| Install, open, update while open and remove while open in the rustyfiles store, with a local add-on list | Passed. No program or add-on folder was left behind |
| Opening it twice | The window already open comes to the front |
| Locking the screen | The vault locked in about 0.4 s |
| Shutting down with a vault open | The vault closed cleanly and the sample file was intact |
| Simulated sleep notice from Windows | The vault locked before Windows was released |
| Real sleep with a vault open | **Not tested yet** |
| Windows Home, ARM64 and other Windows builds | **Not tested** |

### Memory and idle use

Measured on the PC above with a vault open. One round starts the program again, opens and closes the settings and closes the window to the tray. Private memory, in MB:

| | Window | Elevated helper |
|---|---|---|
| After 5 warm-up rounds | 110.7 | 27.2 |
| 30 rounds, then 60 s of rest | 110.8 | 27.0 |
| 30 more rounds, then 60 s of rest | 115.2 | 26.9 |

Handles and threads fell between the two rests. A second run checked the 4 MB rise: 210 rounds with no vault open, without closing to the tray, stayed between 102.1 and 103.2 MB after the first 30. At rest, both processes used 0.000 s of CPU in 45 s, and the window used 0 % of the GPU.

## Reporting a problem

Open an issue with your Windows version, the steps and the message you saw. Never post a password, a recovery key or a vault file.

## Licence

[MIT](LICENSE)
