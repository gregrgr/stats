# Stats for Windows

A native Windows 10/11 system monitor built with **C# / WPF (.NET 8)** and **LibreHardwareMonitor**, faithfully modeled after [exelban/stats](https://github.com/exelban/stats) for macOS.

## Features

- **Floating / Dockable Status Bar + System Tray**:
  - Snap to **Top Right / Top Center / Top Left / Taskbar Overlay / Bottom Right**, or drag freely anywhere on screen.
  - Auto-hides automatically during fullscreen apps/games.
  - System Tray icon with live **App / CPU% / RAM%** icon modes and quick right-click controls.
- **9 Local Monitoring Modules**:
  - **CPU**: Total / System / User / Idle usage, per-core column chart, temperature, frequency, power, 1m/5m/15m load averages, uptime, top processes (click to lock & kill).
  - **GPU**: Multi-GPU support (AMD / NVIDIA / Intel via LibreHardwareMonitor + PDH), utilization & VRAM history charts, temperature, core/memory clocks, fan speed, power, top GPU processes.
  - **RAM**: Used / App / Kernel (Wired) / Cached / Free / Swap breakdown, memory pressure indicator, segmented bar, history chart, top memory processes.
  - **Disk**: All mounted fixed & removable drives with capacity bars, real-time Read/Write speed chart, expandable SMART telemetry (temperature, health %, total written, power-on hours), click drive to open Explorer, top I/O processes.
  - **Sensors**: Real-time hardware Temperatures, Voltages, Powers, Currents, Clocks, and Fans (RPM / %), plus computed summary sensors (`Average CPU`, `Hottest CPU`, `Hottest GPU`, `Fastest fan`). Click any sensor row in the popup to expand an inline 120-point sparkline.
  - **Network**: Live Upload/Download speed, mirrored bandwidth chart, ICMP connectivity 30×3 grid with latency & jitter, cumulative session traffic with reset, active interface/Wi-Fi SSID/MAC/Link speed/DNS, copyable Local & Public IP (with country flag), active network processes.
  - **Battery**: Charge level, charging/AC status, remaining time, charge history chart, health bar (Max vs Designed capacity), cycles, voltage, current, wattage.
  - **Bluetooth**: Connected Classic & BLE devices with real-time battery percentage readouts via Windows PnP (`DEVPKEY_Bluetooth_BatteryLevel`).
  - **Clock**: Interactive monthly calendar (with optional week numbers & click-to-copy date) + customizable world clocks with live analog clock faces.
- **All 15 Status Bar Widgets**:
  - `Mini`, `LineChart`, `BarChart`, `PieChart`, `Tachometer`, `Speed`, `NetworkChart`, `Memory`, `Battery`, `BatteryDetails`, `Stack`, `Dot`, `Label`, `Text` (template variables), `Icon` (animated fan rotation).
- **Combined Modules (OneView / Portal)**:
  - Merge all active modules with `Widgets` (custom spacing & separators), `AppIcon`, `MiniBars`, `ConcentricRings`, or `ArcDial`, plus stacked Combined Portal popup and `Alt+Click` alternate details.
- **Settings, Hardware Dashboard & First-Run Setup Wizard**:
  - Split-view Settings window with Hardware Dashboard (CPU, RAM DIMMs, GPUs, Disks, Displays, Motherboard, Uptime), per-module Widget Picker, Popup & Notification thresholds, Dark/Light/System theme, Simplified Chinese & English UI, Start at Login, JSON Export/Import/Reset, and CPU Stress Test.

## Build & Run

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11:

```powershell
# Build
dotnet build G:\github\stats\Windows\StatsWindows.sln -c Release

# Run unit & hardware smoke tests
dotnet test G:\github\stats\Windows\StatsWindows.sln

# Launch app
dotnet run --project G:\github\stats\Windows\src\Stats.App\Stats.App.csproj
```

> **Tip**: Run as Administrator for full motherboard/CPU/GPU hardware temperature, voltage, wattage, and fan sensors via `LibreHardwareMonitorLib`. Without Administrator privileges, Stats gracefully falls back to Win32/PDH/WMI counters.

## CLI Options

- `--reset`: Reset all persisted settings to defaults on launch.
- `--skip-setup`: Skip the first-run setup wizard.
- `--open-settings`: Open the Settings/Dashboard window immediately on launch.
