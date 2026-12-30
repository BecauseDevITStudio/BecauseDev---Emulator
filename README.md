# BC Engine

![BC Engine infinite square sticker](assets/square-loop.svg)

**BC Engine** is a lightweight desktop shell written in **C#** with **Raylib-cs** at a capped 60 FPS VSync loop. It combines a setup and boot sequence, draggable and resizable windows, procedural wallpapers, synthesized PCM sound effects, a file explorer, a download queue, a command terminal, and Chromium host integration on Windows.

## Features

- **Setup and boot sequence**: Animated progress screen (`SPACE` skips straight ahead) followed by a startup logo animation and synthesized chord.
- **Desktop and window manager**: Draggable windows, bottom-right resize handles, maximize/restore toggle, smooth open transitions, toast alerts, `F11` fullscreen switch, and an animated start launcher.
- **Procedural wallpapers and audio**: Three generated `Texture2D` wallpapers (`Blue Bloom`, `Violet Bloom`, and `Emerald Bloom`) plus runtime PCM tone and chord effects with a taskbar `SFX` / `Mute` toggle.
- **BC Explorer**: Tabbed browser over `Project`, `Downloads`, `BCSystem`, and file `Preview`, with folder traversal, folder/file creation (`+ Folder`, `+ File`), and refresh controls.
- **BC Chrome**: Tabbed browser bar with back/forward history, URL normalization, Google search fallback for plain queries, a local `BCSystem/startpage.html` launch page, and embedded Chromium hosting via Win32 `SetParent` and `MoveWindow` using an isolated profile directory (`BCSystem/ChromeProfile`).
- **BC Downloads**: Asynchronous HTTP downloader saving files directly into `Downloads` without automatic execution and appending download entries to `BCSystem/sandbox_guard.log`.
- **BC System**: Displays machine name, logical core count, working-set RAM usage, active window size, and live FPS alongside wallpaper and fullscreen buttons.
- **Per-app proxy routing**: Optional proxy string stored in `BCSystem/proxy.txt` applies only to the shell's `HttpClient` handler and launched Chromium arguments without modifying system-wide Windows network settings.
- **Windows Sandbox configuration**: Includes `BC_Sandbox.wsb` mounting the project folder read-only with clipboard and printer redirection disabled for disposable runs on supported Windows editions.

## Terminal Commands

| Command | Action |
| --- | --- |
| `help` | List available commands inside `BC Terminal` |
| `ls` | Print directory entries from the active folder |
| `cd DIR` / `cd ..` | Enter a subfolder or move up one level |
| `mkdir NAME` | Create a new directory |
| `touch NAME` | Create an empty file |
| `rm NAME` | Delete a file or directory |
| `cat FILE` | Print a short preview of a file |
| `dl URL` | Queue a file download into `Downloads` and log it |
| `chrome URL` | Launch the URL in the embedded Chromium view |
| `proxy URL` / `proxy off` | Set or clear the app-scoped proxy in `BCSystem/proxy.txt` |
| `ip` | Check the external IP seen by the shell's `HttpClient` |
| `sandbox` | Launch `BC_Sandbox.wsb` on systems with Windows Sandbox enabled |
| `publish` | Build a self-contained `win-x64` binary in `publish/` |
| `f11` | Toggle fullscreen mode |
| `theme` | Cycle through the three procedural wallpapers |
| `reboot` | Replay the setup and boot animations |
| `clear` | Clear terminal output |

## Project Layout

- `Program.cs` — Main loop, window manager, procedural textures, PCM audio, browser bridge, downloader, and terminal command runner.
- `mini_studio.csproj` — .NET project configuration (`AllowUnsafeBlocks` enabled for Win32 handle access and audio buffer loading).
- `BC_Sandbox.wsb` — Read-only Windows Sandbox profile copying the project into `C:\RunBC` at logon.
- `BCSystem/` — Runtime directory holding `kernel.ini`, `startpage.html`, optional `proxy.txt`, `sandbox_guard.log`, and local `ChromeProfile/`.
- `Downloads/` — Destination folder for files saved through `BC Downloads` or `dl URL`.
- `assets/square-loop.svg` — Animated banner sticker.

## Requirements

- Windows 10 or Windows 11 (x64)
- .NET SDK 8.0 or newer
- Google Chrome or Microsoft Edge installed for the embedded Chromium view

## Build and Run

```powershell
dotnet add package Raylib-cs
dotnet run
```

To produce a standalone executable for testing inside a virtual machine or Windows Sandbox:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

## Security Note

Running `BC Engine` directly on a host OS executes with normal user permissions. Do not run untrusted binaries downloaded into `Downloads/` on your primary system; inspect or test them inside Windows Sandbox (`BC_Sandbox.wsb` on Pro/Enterprise editions) or a separate virtual machine with snapshots.
<img width="2560" height="1600" alt="2026-12-30_15-51-08" src="https://github.com/user-attachments/assets/f36b08ea-a723-4824-8162-29cab47ef7fa" />
<img width="2560" height="1600" alt="2026-12-30_15-50-37" src="https://github.com/user-attachments/assets/8f23d791-1c9e-47d5-afd9-28feb3ee734d" />
<img width="2560" height="1600" alt="2026-12-30_15-50-28" src="https://github.com/user-attachments/assets/3c45ecbf-5972-47e2-92dd-9a2650658b3e" />
<img width="2560" height="1600" alt="2026-12-30_15-50-14" src="https://github.com/user-attachments/assets/0a401a83-de92-4f32-a7f7-a8d30b9b2519" />
