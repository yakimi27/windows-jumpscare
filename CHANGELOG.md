# Changelog

All notable changes to **Windows Jumpscare** will be documented in this file.

## [1.1.0] - 2026-12-04

### Added
- **Windows 11 Fluent UI Redesign**: Refreshed `SettingsWindow` with card-based Windows 11 styling, navigation tabs, and a styled WPF system tray context menu.
- **Custom Jumpscare Importer**: Added a **Custom Jumpscare** tab to import single images, multi-frame image sequences, or local folders (`.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.tif`, `.tiff`, `.ico`, `.webp`) alongside optional `.wav` scream audio and custom frame delay.
- **Custom Trigger Probability (`1 in N`) & New `Fast` Preset**: Added a 5th frequency tier (**Fast** — `1 in 99,635` per 3s) and a direct numeric `1 in N` odds input box synced with the frequency slider.
- **Stealth Mode & Single-Instance Enforcement**: Added an option to completely hide the system tray icon; launching `WindowsJumpscare.exe` again signals the running instance via IPC to open and focus Settings instead of starting duplicate processes.
- **Multi-Monitor & Per-Monitor DPI Support**: Jumpscares now position accurately on the active monitor and spawn synchronized fullscreen overlays across all connected displays.
- **Global Debug Hotkey**: Added `Ctrl + Shift + J` global shortcut in `Debug` builds for instant testing.
- **Installer Improvements**: Updated Inno Setup (`installer.iss`) to `1.1.0` with 64-bit install mode, optional startup task, automatic termination of background/stealth instances during upgrades/uninstalls, and startup registry cleanup on uninstall.

### Changed
- **Target Framework**: Migrated `Core` and `Desktop` projects to **.NET 11** (`net11.0` / `net11.0-windows`).

### Fixed
- **Audio Device Disconnect Resilience**: Replaced `MediaPlayer` with `SoundPlayer` and error guards so unplugging or switching headphones/speakers no longer crashes playback or mutes subsequent scares.
- **Switching Race Condition**: Synchronized `Loop.OnTriggered` and character switching with `_loadLock` and window lifecycle checks.
- **Topmost Z-Order Preemption**: Re-asserted `HWND_TOPMOST` when showing jumpscare overlays so fullscreen windows/overlays cannot obscure scares.
- **Startup & Global Exception Handling**: Added `DispatcherUnhandledException` and `AppDomain.CurrentDomain.UnhandledException` logging plus corrupted/missing frame guards in `FrameCache`.
- **Concurrent Config Writes**: Used unique temporary filenames and locking in `ConfigService.Save` to prevent `IOException` collisions.
- **Tray Window Restore**: Restores minimized `SettingsWindow` back to `WindowState.Normal` when activated from the tray or secondary launch.
- **Registry Permissions & Loop Shutdown**: Handled restricted registry errors in `AutostartManager` and added graceful `CancellationToken` shutdown to `Loop`.

## [1.0.0] - Initial Release
- Initial public release featuring 17 built-in FNAF 2 & FNAF 3 animatronic jumpscares, background tray execution, randomized probability loop, live preview settings UI, and Windows startup integration.
