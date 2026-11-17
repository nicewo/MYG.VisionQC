# MYG.VisionQC — agent rules (read fully, keep short)

Multi-camera vision quality-control station for production lines. Brand: **MYG Tech**.
Behaviour spec: `docs/SPEC.md`. Read ONLY the SPEC sections your task names.

## Stack (fixed — do not change)
- .NET 8, C# 12, nullable enabled, file-scoped namespaces
- `src/MYG.VisionQC.Core`   net8.0 — models, recipes, measurements, engine. NO UI, NO OpenCV, NO hardware refs.
- `src/MYG.VisionQC.Camera` net8.0-windows — OpenCvSharp4.Windows camera sources
- `src/MYG.VisionQC.Io`     net8.0 — System.IO.Ports, Sharp7 output devices
- `src/MYG.VisionQC.App`    net8.0-windows WPF — CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting DI
- `tests/MYG.VisionQC.Tests` xUnit, references Core (+Io where needed)
- QR: ZXing.Net (in Core, operates on GrayImage)

## Rules
- Do the task in the task file. Touch only the files it lists (create them if missing). Do not refactor other code.
- Do not explore the repo beyond the listed files + this file. Do not read `docs/SPEC.md` sections not referenced.
- Never use the words Realtekno, Audi, Sermak, Tank Blocker or any customer name. Brand text = "MYG Tech".
- Measurements are pure functions on `GrayImage` (byte[] gray, Width, Height). They never mutate input; they return `MeasurementResult` incl. overlay primitives.
- UI strings go through `Loc` (TR default, EN). Code, identifiers, comments: English.
- No secrets, IPs or COM ports hardcoded except defaults in `AppSettings` (127.0.0.1 / COM1).
- Finish by running `dotnet build MYG.VisionQC.sln -v q --nologo` (and `dotnet test` if you touched Core/tests). Fix your own errors. Then stop — no summary essays.
