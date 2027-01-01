# Windows Edge Light

A lightweight WPF application that adds a customizable glowing edge light effect around your monitors on Windows. Perfect for ambient lighting during video calls, streaming, or just adding a professional touch to your workspace.

## Features

- **Automatic Updates**: Built-in update system checks GitHub Releases for new versions
- **Multi-Monitor Support**: Display on your primary monitor, switch to another monitor, or show on all monitors simultaneously
- **DPI Aware**: Properly handles high-DPI displays (4K monitors with scaling)
- **Fluent Design**: Modern UX that fits in with the Windows look and feel
- **Click-Through Transparency**: Overlay doesn't interfere with your work - all clicks pass through to applications beneath
- **Customizable Brightness**: Adjust opacity with easy-to-use controls
- **Adjustable Color Temperature**: Shift the edge light from cooler (blue-ish) to warmer (amber) tones
- **Adjustable Frame Shape**: Set the width, corner radius, and gap from the display edge in Settings
- **Toggle On/Off**: Quickly enable or disable the edge light effect
- **Hideable Controls**: Hide the control toolbar for a cleaner look, restore via tray menu
- **Always On Top**: Stays visible above all other windows
- **Persistent Settings**: Brightness, color temperature, on/off state, and preferences are saved across restarts
- **Settings Window**: Dedicated settings panel with sliders and control-bar customization
- **Exclude from Screen Capture**: Optional setting to hide the edge light from screen sharing (Teams, Zoom) and screenshots
- **Keyboard Shortcuts**: 
  - `Ctrl+Shift+L` - Toggle light on/off
  - `Ctrl+Shift+Up` - Increase brightness
  - `Ctrl+Shift+Down` - Decrease brightness
- **Gradient Effect**: Beautiful white gradient with subtle blur for a professional look

## Screenshots

The application creates a smooth, glowing border around the edges of your primary monitor:

- Adjustable brightness levels (20% to 100% opacity)
- Soft blur effect for a natural glow
- Minimal UI controls that fade in on hover

![Windows Edge Light](HeroImage.png)

## Installation

### Option 1: Download Pre-built Executable

Download the latest `WindowsEdgeLight.exe` from the [Releases page](https://github.com/shanselman/WindowsEdgeLight/releases). This is a single-file executable that includes everything you need - no .NET installation required!

### Option 2: Build from Source

#### Prerequisites

- Windows 10 or later
- .NET 10.0 SDK for building

#### Building from Source

1. Clone this repository:
   ```bash
   git clone https://github.com/shanselman/WindowsEdgeLight.git
   cd WindowsEdgeLight
   ```

2. Build the project:
   ```bash
   cd WindowsEdgeLight
   dotnet build
   ```

3. Run the application:
   ```bash
   dotnet run
   ```

#### Creating a Single-File Executable

To create a standalone executable:
```bash
cd WindowsEdgeLight
dotnet publish -c Release /p:DebugType=None /p:DebugSymbols=false
```

The executable will be in `bin\Release\net10.0-windows\win-x64\publish\WindowsEdgeLight.exe`

**Note**: WPF applications cannot use AOT compilation or aggressive trimming. The single-file executable is self-contained and compressed (~72MB) but includes the full .NET runtime.

## Usage

1. Launch `WindowsEdgeLight.exe`
2. The edge light will appear around your primary monitor
3. Control toolbar appears at the bottom center with these buttons:
   - 🔅 **Decrease Brightness** - Reduces opacity
   - 🔆 **Increase Brightness** - Increases opacity
   - 🔥 **Warmer Color** - Shifts the glow towards a warmer, amber tone
   - ❄️ **Cooler Color** - Shifts the glow towards a cooler, blue-ish white
   - 💡 **Toggle Light** - Turn the effect on/off
   - 🖥️ **Switch Monitor** - Move to next monitor (if multiple monitors)
   - 🖥️🖥️ **All Monitors** - Show on all monitors (if multiple monitors)
   - ⚙️ **Settings** - Adjust appearance, capture exclusion, and control visibility
   - ✖ **Exit** - Close the application
4. Hide the control toolbar for a cleaner look using the tray menu (right-click tray icon → "Hide Controls")

### Frame Shape

Open ⚙️ **Settings** and use the **Frame Shape** sliders. Changes show live and are
saved across restarts.

| Slider | Range | Default |
| --- | --- | --- |
| **Width** | 10-150 px | 80 px |
| **Corner radius** | 0-200 px | 100 px |
| **Gap from edge** | 0-100 px | 20 px |

Set **Corner radius** and **Gap from edge** to 0 for a square frame that touches the
display edges. Sizes are device-independent pixels, so they scale with your display.

### Typing Reveal

**Typing reveal** also opens a hole around the text caret when you type near the
edge light, independently of the pointer hole. It stays open for 2.5 seconds after
the last typing key, then fades away over 500 ms. Both holes have a fixed
140-device-independent-pixel diameter.

Typing reveal is enabled by default. Turn off **Automatically reveal where I'm
typing** in Settings to disable it; your choice is saved. Turning the light off
also suspends typing tracking.

The app detects keyboard activity without decoding, collecting, or storing typed
text. It uses the Windows system caret with a UI Automation fallback. Support is
best-effort: custom editors, empty fields, IMEs, virtual keyboards, and speech
input may not expose usable caret/activity information. Navigation and ordinary
keyboard shortcuts do not activate the reveal. If the caret cannot be located,
no typing hole is shown; the pointer hole still works. Elevated applications and
secure desktops are not guaranteed to work; no administrator access is required.

### Screen Sharing Mode

When sharing your screen on video conferencing apps (Teams, Zoom, etc.), you may want the edge light to be visible to you but invisible to viewers. Enable **"Exclude from Screen Capture"** via:
- Open ⚙️ **Settings** from the control toolbar and enable **Exclude from Screen Capture**, or
- Right-click the tray icon → "Exclude from Screen Capture"

**Note**: When this setting is enabled, the edge light will also be excluded from screenshots taken with Windows Snipping Tool, PrintScreen, or other capture tools.

### Keyboard Shortcuts

- **Ctrl+Shift+L**: Toggle the edge light on/off
- **Ctrl+Shift+Up**: Increase brightness
- **Ctrl+Shift+Down**: Decrease brightness
- **Taskbar**: Right-click the taskbar icon for a menu with toggle, brightness, and color temperature controls

## Technical Details

### Architecture

- **Framework**: .NET 10.0 WPF (Windows Presentation Foundation)
- **Language**: C#
- **UI**: XAML with transparent window overlay
- **Monitor Detection**: Windows Forms Screen API for accurate multi-monitor support

### Key Features Implementation

- **Click-Through**: Uses Win32 `WS_EX_TRANSPARENT` and `WS_EX_LAYERED` window styles
- **DPI Scaling**: Converts physical pixels to WPF Device Independent Pixels for proper sizing
- **Primary Monitor**: Uses `Screen.PrimaryScreen.Bounds` with DPI correction
- **Gradient Border**: Custom Rectangle with LinearGradientBrush and BlurEffect

## Multi-Monitor Support

The application supports flexible multi-monitor configurations:
- Starts on the primary monitor
- Switches between connected monitors from the toolbar or tray menu
- Can display the edge light on every connected monitor simultaneously
- Handles per-monitor DPI scaling and mixed monitor arrangements

## Development

### Project Structure

```
WindowsEdgeLight/
├── WindowsEdgeLight/
│   ├── App.xaml              # Application entry point
│   ├── App.xaml.cs
│   ├── MainWindow.xaml       # Main UI layout
│   ├── MainWindow.xaml.cs    # Application logic
│   ├── WindowsEdgeLight.csproj
│   └── AssemblyInfo.cs
└── README.md
```

### Building

Requires:
- Visual Studio 2022 or later (with .NET desktop development workload)
- Or .NET 10.0 SDK for command-line builds

## Version History

**Note**: Versions are automatically managed using GitVersion based on Git tags.

### v0.6 - Automatic Update System
- Integrated Updatum for automatic updates from GitHub Releases
- Beautiful update dialog with release notes
- Download progress tracking
- One-click install for new versions
- See [UPDATUM_INTEGRATION.md](UPDATUM_INTEGRATION.md) for details

### v0.3 - Global Hotkeys and Taskbar Support
- Added global hotkeys for brightness control (Ctrl+Shift+Up/Down)
- Fixed taskbar overlap - window now respects taskbar area
- Added taskbar icon for easy right-click close
- Removed conflicting exit hotkey
- Added custom ring light icon
- Added assembly information with author details

### v0.2 - Primary Monitor Display Fix
- Fixed window to display on primary monitor only
- Added proper DPI scaling support for high-resolution displays
- Resolved namespace conflicts with Windows Forms integration
- Improved multi-monitor setup compatibility

### v0.1 - Initial Release
- Basic edge light overlay functionality
- Customizable brightness controls
- Toggle and keyboard shortcut support
- Click-through transparency

## License

This project is licensed under the MIT License; see [LICENSE](LICENSE).

## Contributing

Contributions are welcome! Feel free to:
- Report bugs
- Suggest new features
- Submit pull requests

## Acknowledgments

Inspired by the need for professional lighting effects during video conferences and streaming setups.

---

**Note**: This application is designed for Windows only and requires the .NET 10.0 runtime.
