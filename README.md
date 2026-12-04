# Windows Jumpscare

<p align="center">
  <img src="Desktop/Assets/Icon/windowsJumpscare.ico" alt="Windows Jumpscare Logo" width="96" height="96" />
</p>

<p align="center">
  <strong>A stealthy, lightweight background prank utility for Windows that triggers nostalgic, full-screen horror jumpscares at randomized intervals.</strong>
</p>

<p align="center">
  <a href="https://github.com/yakimi27/windows-jumpscare/releases/tag/v1.1.0"><img src="https://img.shields.io/badge/Release-v1.1.0-blue?logo=github" alt="Release v1.1.0" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/11.0"><img src="https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet" alt=".NET 11" /></a>
  <a href="https://learn.microsoft.com/en-us/dotnet/desktop/wpf/"><img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?logo=windows" alt="Platform: Windows" /></a>
  <a href="https://jrsoftware.org/isinfo.php"><img src="https://img.shields.io/badge/Installer-Inno%20Setup-orange" alt="Inno Setup" /></a>
  <a href="https://github.com/yakimi27/windows-jumpscare"><img src="https://img.shields.io/badge/Roster-17%2B%20Characters-red" alt="17+ Characters" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-green" alt="MIT License" />
  </a>
</p>

---

<p align="center">
  <img src="docs/assets/jumpscare_demo.gif" alt="Jumpscare Demo" width="720" />
</p>

---

## Downloads & Installation

Choose the distribution format that best fits your needs:

| Package | Type | Prerequisites | Description |
|:---|:---:|:---:|:---|
| **[WindowsJumpscare-Setup.exe](https://github.com/yakimi27/windows-jumpscare/releases)** | **Installer** | *None* | **Recommended.** Guided setup wizard, creates Start Menu shortcuts and optional Desktop icon, includes full uninstaller. |
| **[WindowsJumpscare-SelfContained.zip](https://github.com/yakimi27/windows-jumpscare/releases)** | **Portable** | *None* | Standalone portable bundle. Pre-packaged with the .NET 11 runtime — extract and run anywhere without installing anything. |
| **[WindowsJumpscare-FrameworkDependent.zip](https://github.com/yakimi27/windows-jumpscare/releases)** | **Portable (Lightweight)** | [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) | Minimal file size download for users who already have .NET 11 installed on their system. |

---

## Features

- **17 Built-In Animatronic Jumpscares**: Complete cast of FNAF 2 and FNAF 3 animatronics with authentic frame animations and screams.
- **Stealth Mode & Single-Instance Enforcement**: Operates quietly in the Windows notification tray with a styled WPF menu, or completely hides its tray icon in **Stealth mode** — re-launching `WindowsJumpscare.exe` signals the running instance to open Settings instead of spawning duplicate processes.
- **Multi-Monitor & Per-Monitor DPI Overlays**: Transparent, top-most borderless windows dynamically scaled and synchronized across **all connected displays**, re-asserting topmost Z-order over fullscreen apps.
- **Windows 11 Fluent Settings GUI**:
  - **Live Animated Preview**: Real-time thumbnail preview cycling through animation frames directly inside the settings window.
  - **5-Tier Frequency Slider & Custom `1 in N` Odds**: Presets ranging from *Rare* (`1 in 1,000,000` every 3s) to *Fast* (`1 in 99,635` every 3s), plus direct numeric input for exact `1 in N` trigger probabilities.
  - **Built-In Custom Jumpscare Importer**: Import single images, multi-frame sequences, or entire folders (`.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.tif`, `.tiff`, `.ico`, `.webp`) with optional custom `.wav` scream audio and custom frame delay directly from the UI.
  - **Instant Trigger Button**: Quick `⚡ Test Jumpscare` button for instant pranks and testing.
- **Global Debug Shortcut**: Press `Ctrl + Shift + J` anywhere in Windows when running a `Debug` build to trigger a jumpscare immediately.
- **Windows Autostart Integration**: One-click toggle switch to register or unregister the app in Windows Startup registry (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
- **Resilient Audio & Near-Zero Memory Footprint**: Uses `SoundPlayer` to survive audio output device disconnects/switches, alongside pre-cached bitmap frames, aggressive GC, and Win32 working-set trimming (`SetProcessWorkingSetSize`) to idle at negligible RAM usage.

https://github.com/user-attachments/assets/5c2a31c7-91f1-40b5-80c1-8bdb9ce36ce8

---

## Character Roster

The app comes loaded with 17 jumpscares from **Five Nights at Freddy's 2 & 3**:

| Era | Character | Frame Count | Playback Speed (Frame Delay) |
|:---|:---|:---:|:---:|
| **FNAF 2** | Toy Freddy | 18 frames | 60 ms |
| **FNAF 2** | Toy Bonnie | 13 frames | 60 ms |
| **FNAF 2** | Toy Chica | 13 frames | 50 ms |
| **FNAF 2** | Mangle | 16 frames | 60 ms |
| **FNAF 2** | Withered Freddy | 36 frames | 50 ms |
| **FNAF 2** | Withered Bonnie | 16 frames | 50 ms |
| **FNAF 2** | Withered Chica | 12 frames | 60 ms |
| **FNAF 2** | Withered Foxy | 15 frames | 60 ms |
| **FNAF 2** | The Puppet | 15 frames | 50 ms |
| **FNAF 2** | Withered Golden Freddy | 13 frames | 60 ms |
| **FNAF 3** | Springtrap (from center) | 41 frames | 60 ms |
| **FNAF 3** | Springtrap (from right) | 41 frames | 40 ms |
| **FNAF 3** | Phantom Freddy | 21 frames | 50 ms |
| **FNAF 3** | Phantom Chica | 16 frames | 50 ms |
| **FNAF 3** | Phantom Foxy | 13 frames | 50 ms |
| **FNAF 3** | Phantom Balloon Boy | 12 frames | 50 ms |
| **FNAF 3** | Phantom Puppet | 9 frames | 444 ms |

---

## Probability System

The application runs an asynchronous timer that rolls for a jumpscare every **3 seconds** (`Task.Delay(3000)`):

| Setting Level | Slider Value | Chance per 3s Tick | Approx. Average Wait Time |
|:---|:---:|:---|:---|
| **Rare** | `1` | `1 in 1,000,000` | ~34.7 days of continuous runtime |
| **Default** | `2` | `1 in 749,635` | ~26.0 days of continuous runtime |
| **Increased** | `3` | `1 in 449,635` | ~15.6 days of continuous runtime |
| **Frequent** | `4` | `1 in 249,635` | ~8.6 days of continuous runtime |
| **Fast** | `5` | `1 in 99,635` | ~3.5 days of continuous runtime |
| **Custom** | *Input box* | `1 in N` (`1` – `2,147,483,647`) | User-defined (`N × 3s` average) |

> [!TIP]
> You never have to wait for random chance to see a jumpscare — enter custom odds (e.g., `1 in 10`), click **`⚡ Test Jumpscare`** in Settings, right-click the tray icon and select **`Trigger jumpscare`**, or press **`Ctrl + Shift + J`** anywhere in Windows (in `Debug` builds).

---

## Adding Custom Jumpscares

### Option 1: In-App Importer (Recommended)
1. Open **Windows Jumpscare** settings and switch to the **Custom Jumpscare** tab.
2. Enter a display name and choose **Select Image(s)...** or **Select Folder...** (`.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.tif`, `.tiff`, `.ico`, `.webp`).
3. *(Optional)* Pick a custom `.wav` sound via **Select Audio (.wav)...** and set the **Frame duration** in milliseconds.
4. Click **`+ Save Custom Jumpscare`** — it will appear immediately in the character selector (with a **Remove** button when selected).

### Option 2: Manual JSON Configuration
Custom configuration is stored in:
```
%LOCALAPPDATA%\yakimi27\WindowsJumpscare\jumpscareConfig.json
```

#### Config Schema:
```json
{
  "Jumpscares": [
    {
      "Name": "Custom Monster",
      "AssetsPath": "C:\\Jumpscares\\custom_monster",
      "FrameAmount": 20,
      "FrameFrequency": 50,
      "IsCustom": true,
      "FramePaths": [],
      "AudioPath": "C:\\Jumpscares\\custom_monster\\scream.wav"
    }
  ]
}
```

---

## Architecture

```
windows-jumpscare/
├── Core/                   # Decoupled .NET 11 class library
│   ├── ConfigModels/       # Models for user config and jumpscare configurations
│   ├── Interfaces/         # Contracts for managers and config services
│   ├── Managers/           # Logic for Autostart, Jumpscares, and User preferences
│   ├── Services/           # Atomic JSON file storage with temp write swap
│   └── Loop.cs             # Background randomized timer engine
│
├── Desktop/                # WPF + WinForms desktop client
│   ├── Assets/             # Animatronic frame sequences and scream audio
│   ├── Services/           # Bitmap decoder and frame cache (FrameCache)
│   ├── Views/              # JumpscareWindow (fullscreen) & SettingsWindow (WPF)
│   └── App.xaml.cs         # System tray lifecycle, memory trimming, and dispatcher
│
└── WindowsJumpscare.slnx   # Modern .NET solution file
```

---

## Building & Publishing from Source

### Prerequisites
- Windows 10 or 11 (x64)
- [.NET 11.0 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)

### 1. Build & Run Locally
```bash
# Clone the repository
git clone https://github.com/yakimi27/windows-jumpscare.git
cd windows-jumpscare

# Restore and run (Release)
dotnet run --project Desktop/Desktop.csproj -c Release

# Run in Debug mode (enables global Ctrl + Shift + J trigger shortcut)
dotnet run --project Desktop/Desktop.csproj -c Debug
```

### 2. Publish Self-Contained Release (Embedded .NET Runtime)
```powershell
dotnet publish Desktop/Desktop.csproj -c Release -r win-x64 --self-contained true -o dist/app
Compress-Archive -Path dist/app/* -DestinationPath dist/WindowsJumpscare-SelfContained.zip -Force
```

### 3. Publish Framework-Dependent Release (Lightweight)
```powershell
dotnet publish Desktop/Desktop.csproj -c Release -r win-x64 --self-contained false -o dist/app-nsc
Compress-Archive -Path dist/app-nsc/* -DestinationPath dist/WindowsJumpscare-FrameworkDependent.zip -Force
```

### 4. Build Windows Setup Installer (Inno Setup 6)
```powershell
iscc installer.iss
# Outputs dist/WindowsJumpscare-Setup.exe
```
---

## Disclaimer & Safety Warning

> [!CAUTION]
> **Photosensitivity & Audio Warning:**  
> This application contains sudden, rapid full-screen flashing visuals and intense, loud screaming sounds.
> - Do **NOT** use on individuals with photosensitive epilepsy, seizure conditions, or heart conditions.
> - Intended solely for harmless, consensual pranks and entertainment.

---

## License

Distributed under the [MIT License](LICENSE).

## Acknowledgements

- Demo video recorded with [Recordly](https://github.com/webadderallorg/Recordly) — an open-source screen recorder.
- Original character artwork and sound inspirations from Scott Cawthon's *Five Nights at Freddy's*.
