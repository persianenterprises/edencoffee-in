# Persi Mac Desktop v2 — Windows 11 64-bit (x64) ONLY

Native C# WinForms desktop shell. Not a website, not a mockup, no browser.
Original implementation/assets; no Apple system files. Windows stays underneath.

## Install (recommended)
1. Unzip.
2. Double-click `INSTALL.bat`.
   - Refuses to run unless: PROCESSOR_ARCHITECTURE=AMD64 AND Windows build >= 22000 (Windows 11).
   - Compiles both exes as **/platform:x64** with the 64-bit compiler built into Windows
     (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), with a Win11 + PerMonitorV2 DPI manifest.
   - Installs to `%LOCALAPPDATA%\Programs\PersiMacDesktop` (no admin needed).
   - Creates Start Menu shortcut "Persi Mac Desktop".
   - **Automatic startup**: HKCU Run entry `PersiMacDesktop` (toggle in Settings > Startup).
   - Settings persist in `%AppData%\PersiMacDesktop\settings.ini`.
3. Menu bar (top) + Dock (bottom) appear; **Windows taskbar, Start button and desktop
   icons are hidden** (complete replacement, guard re-hides every 2s), menu/Dock space
   reserved via AppBar so maximized apps stay clear.

No-install trial: `BUILD_AND_RUN.bat` (same Win11 x64 gates, builds beside the sources).

## Recovery / uninstall (safe, reversible)
- Quit: tray right-click > Quit, or system menu > Quit — taskbar/icons restored automatically.
- Emergency: `RESTORE_TASKBAR.bat` (in install folder and zip) — closes Persi, restarts Explorer.
- `PersiMacDesktop.exe --restore-taskbar` — restores taskbar without starting the shell.
- Uninstall: `UNINSTALL.bat` in the install folder — removes startup entry, shortcut and
  program folder, restores taskbar. Settings folder is left for you to delete manually.
- It never replaces explorer.exe as shell and never touches boot/recovery/Task Manager
  (Ctrl+Shift+Esc still works).

## What is real (native Windows integration)
- Traffic lights: internal windows have functional left red/yellow/green; external Windows
  apps (Chrome, Edge, VS Code, Office...) get left traffic lights + right caption buttons
  hidden + Genie/Zoom animations from the bundled PersiMacButtons engine (active window).
- Dock launches/focuses real apps (Process.Start), running dots, magnification, reorder persisted.
- Menu bar shows real foreground app name; clock/battery real; volume via real media keys.
- Spotlight (Alt+Space) searches real Start Menu apps + Desktop/Documents/Downloads files.
- Launchpad (Ctrl+Alt+L) grids real installed Start Menu apps.
- Finder works on the real filesystem (rename/delete/new folder; delete is permanent, warned).
- Mission Control lists real open windows (EnumWindows), click to focus, virtual desktops via Win+Tab/Win+Ctrl+D.
- Hotkeys: Alt+Space, Ctrl+Alt+L/D/N, Ctrl+Alt+M pauses Mac buttons.

## Honest limits (read before installing)
- **Built on Linux, NOT compile-tested on Windows.** No Windows/.NET compiler exists in the
  build environment, so the first compile happens on your PC during INSTALL.bat. If a build
  error appears, screenshot it and send it — that is the real test.
- Unsigned self-built exe: Smart App Control may block it. Right-click > Properties > Unblock.
  Source is in the zip so you can read everything it does.
- Wi-Fi / Bluetooth / brightness toggles in Control Center are labelled **Simulated** — they do
  not change Windows (that needs admin/driver APIs). Weather is unavailable offline. Everything
  else above is real; nothing claims success Windows did not perform.
- External-window buttons cover the active window only; background windows keep Windows
  buttons until clicked. Primary monitor for menu bar/Dock in this release.
- Green button = Windows maximize/restore, not macOS fullscreen Spaces behaviour.
