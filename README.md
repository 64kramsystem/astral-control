# Astral Control

A Windows tray app for the ASUS ROG Astral RTX 5090 OC (`10DE:2B85`, subsystem `1043:89E3`). It controls the board power limit and both fan channels, and watches the six 12V-2x6 currents.

## Install

1. Exit GPU Tweak III and disable its automatic startup so the two apps do not compete for control.
2. Run [AstralControl-Setup.exe](https://github.com/64kramsystem/astral-control/releases/download/v0.1.3/AstralControl-Setup.exe) and approve elevation.
3. Leave **Start in the tray when I sign in** checked for automatic startup. Click **Install**, then **Finish**.

Setup installs the app, `5090 450W.xml` and `LICENSE.txt` in `C:\Program Files\Astral Control` and adds a Start menu shortcut. It registers a Task Scheduler entry for the administrator account running setup. The entry launches the app elevated in the tray at sign-in without another UAC prompt. Rerun setup with the checkbox cleared to disable startup.

To uninstall, choose **Exit** from the tray menu, then remove **Astral Control** in **Settings → Apps → Installed apps**. This removes the sign-in task and leaves personal settings intact.

The app uses .NET Framework 4.8 and the NVIDIA driver. A [portable ZIP](https://github.com/64kramsystem/astral-control/releases/download/v0.1.3/AstralControl-win-x64.zip) is also available. Extract all files together and run `AstralControl.exe` manually.

## Use

The saved settings take effect at launch. On first run the cap is **450 W**. If the card is absent, the app shows a blue notice beside the tray for five seconds and exits. This works even when Windows notifications are disabled.

**Apply** saves changes to `%LOCALAPPDATA%\AstralControl\settings.xml`. Closing the window keeps the app running. Click the tray icon to reopen it. Right-click **Exit** to stop monitoring and return both fans to automatic control. Exit leaves the power cap in place.

## Fan profile

`5090 450W.xml` contains the same four points as the Saver 5090 profile in the Windows installer.

| GPU temperature | 50 °C | 65 °C | 75 °C | 85 °C |
| --- | ---: | ---: | ---: | ---: |
| Both fan channels | 40% | 45% | 60% | 100% |

Below 45 °C the firmware controls the fans. From 45 °C to the first point, the first speed applies. The app interpolates between points and waits five seconds before reducing speed. The percentage shown is the requested speed.

To customize the curve, copy the bundled XML, edit its `FanService` points, then use **Browse** and **Apply**. The first `FanService` element supplies both channels. The power cap is independent of the filename. A missing or invalid custom profile falls back to the bundled file.

## Pin warnings

Astral reads all six pins at startup and about every three seconds after that. A brief current spike between readings can go undetected. The power cap and GPU temperature are checked every second.

The diagram looks into the GPU socket with the latch up. Red indicates current above the high setting (default 9.2 A). Orange indicates current below the low setting (default 0.1 A), checked only when the six contacts together carry at least 25 A. Missing sensor data shows dashes.

A pin fault shows a red warning in the lower-right corner of the primary screen without taking keyboard focus. The warning clears when the readings recover. Use borderless fullscreen for games, since exclusive fullscreen can hide other windows.

These are warnings only. The app does not throttle clocks, close games or shut down Windows. See [ASUS guidance on connector warnings](https://www.asus.com/support/faq/1055195/).

## Game benchmarks

Both controllers ran separately on the same Astral RTX 5090 OC at **450 W** and **3440 × 1440**. On the warm passes, Astral averaged **2.80 FPS more** in Borderlands 3 and **2.02 FPS less** in Shadow of the Tomb Raider. Neither app led in both games. All figures below are in FPS.

| Game | Pass | Astral avg | GT3 avg | Astral 1% low | GT3 1% low |
| --- | --- | ---: | ---: | ---: | ---: |
| Borderlands 3 | First | 216.46 | 211.48 | 123.17 | 107.93 |
| Borderlands 3 | Warm | 213.01 | 210.21 | 118.87 | 108.90 |
| Shadow of the Tomb Raider | First | 222.51 | 225.51 | 161.06 | 160.71 |
| Shadow of the Tomb Raider | Warm | 222.87 | 224.89 | 158.91 | 159.00 |

The tests used Astral 0.1.2 and GPU Tweak III 2.2.4.3, in that order. Astral 0.1.3 uses the same polling and fan control code. Each warm pass followed the first run in the same game session. A disk copy interrupted a GT3 Tomb Raider run. We excluded that run and repeated the pair after a restart. The download includes the earlier clean result too.

- Windows 11 guest with direct access to the card, NVIDIA 621.01, Ryzen 9 9950X3D, 8 cores and 16 threads, 40 GiB RAM.
- **Borderlands 3** used DX11, Badass, 100% render scale and uncapped FPS.
- **Shadow of the Tomb Raider** used DX12, TAA, HDR and Ultra ray-traced shadows.

At idle, both apps used the same 24-byte NVAPI request for the six pins. GPU Tweak III’s main process issued it about every 3.0 seconds and its Monitor process about every 3.7 seconds. Astral made one request about every 3.0 seconds.

[Download frame times, polling measurements and methodology](https://github.com/64kramsystem/astral-control/releases/download/v0.1.3/AstralControl-measurements.zip). The 1% low is 1000 divided by the mean duration in milliseconds of the slowest 1% of frames.

## Build and verification

Run `dotnet build -c Release` with a current .NET SDK. The EXE and XML are in `bin/Release/net48`. Run `makensis setup.nsi` with [NSIS 3](https://nsis.sourceforge.io/) to build `bin/AstralControl-Setup.exe`.

Power and cooling use [NVML](https://docs.nvidia.com/deploy/nvml-api/latest/api/group__nvmlDeviceCommands.html). Manual fan control depends on the running app. A normal exit or a temperature or fan error attempts to restore automatic control. A forced process kill cannot run this cleanup.

The read-only sensor request uses the undocumented NVAPI I²C interface described by [Astral Power Monitoring](https://github.com/Timic3/astral-power-monitoring) and [12VHPWR Guard](https://github.com/humza-khalid/12vhpwr-guard/blob/main/astral_i2c.py). In the latch-up view, the six readings from left to right correspond to GPU Tweak III’s Power Detector+ list from pin 6 to pin 1. This order was checked against live readings on an Astral RTX 5090 OC.

## License

[GNU Affero General Public License v3.0 only](LICENSE) (`AGPL-3.0-only`).
