# MYG.VisionQC

MYG.VisionQC is a multi-camera vision quality-control station for production lines. It inspects parts with a set of configurable measurement tools, drives PLC and serial outputs from the result, and keeps a full record of every scan. The software is built from years of field experience on real production floors, where reliability and operator clarity matter more than feature count.

## Features

- **21 measurement tools**: DarkCount, BrightCount, RedCount, MaxBrightRun, LeftEdgeRun, TopEdgeRun, EdgeAngleH, EdgeAngleV, TiltX100, SideAngleL, SideAngleR, GapRunL, GapRunR, VerticalGapMm, NotchLength, BottomProbe, Difference, ReferenceAlign, Qr, ExternalQr, ButtonWait
- **Multi-camera** inspection with per-camera resolution and exposure settings
- **Siemens S7 and UART I/O** for PLC handshake and serial output
- **JSON recipes** per product: ROIs, functions, thresholds, limits, and parameters are stored per recipe
- **NOK image archive**: failed scans are saved for later review
- **Daily logs and SQLite** storage for results and traceability
- **Shift/day summary** in Settings → Scan results: cycle count, OK/NOK, OK %, top 5 failing measurements, CSV export
- **Demo mode** runs the full inspection flow without cameras or PLC hardware
- **TR / EN** user interface

## Download and automatic updates

**[Download MYG VisionQC Setup.exe](https://github.com/nicewo/MYG.VisionQC/releases/latest)**

Run the Setup installer to install the Windows x64 application. Installed copies check GitHub Releases after the operator screen opens, download updates in the background, and ask whether to restart and apply immediately or install the update when the application exits.

Automatic updates are available only for Velopack-installed copies. Developer builds launched from Visual Studio or `dotnet run` do not update themselves.

## Architecture

```mermaid
flowchart LR
    App["MYG.VisionQC.App<br/>(WPF UI, DI host)"] --> Core["MYG.VisionQC.Core<br/>(models, recipes, measurements, engine)"]
    Camera["MYG.VisionQC.Camera<br/>(OpenCvSharp camera sources)"] --> Core
    Io["MYG.VisionQC.Io<br/>(Sharp7 PLC, UART)"] --> Core
    App --> Camera
    App --> Io
```

- `Core` has no UI and no hardware references. Measurements are pure functions on grayscale images.
- `Camera` and `Io` implement hardware access behind interfaces defined by the engine.

## Quick start

Requirements: .NET 10 SDK, Windows 10/11, Visual Studio 2026 (or `dotnet` CLI).

```bash
dotnet build MYG.VisionQC.slnx
dotnet run --project src/MYG.VisionQC.App
```

The application starts in **Demo mode** by default, so it runs without cameras or PLC.

The admin password is **optional**. A new installation has none, so Settings (F2) opens directly. To restrict access, set one in Settings; it can be removed there at any time. Installations that already have a password (older versions started with `1234`) keep it after the update until it is removed.

## Screenshots

![Operator screen](docs/img/operator.png)

![Settings screen](docs/img/settings.png)

## Roadmap

- Modbus TCP
- Omron and Delta PLC support
- GigE cameras
- AI-based anomaly detection

## Contact

MYG Tech

## Lisans

MIT — bkz. [LICENSE](LICENSE). © 2026 Muhammed Yusuf Gültekin (MYG TECH).
Üçüncü taraf bileşenler için bkz. [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
