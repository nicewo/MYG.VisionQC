model: haiku
max_turns: 15
# T19 README + LICENSE (T16 leftovers — samples & Demo.json already exist, do NOT regenerate them)
Files: `README.md`, `LICENSE` only. Read `docs/SPEC.md` S4 table header names and `recipes/Demo.json` only.
- LICENSE: MIT, year 2026, "MYG Tech — Muhammed Gültekin".
- README (English): title "MYG.VisionQC", one-paragraph pitch (multi-camera vision quality-control station for production lines, built from years of field experience); Features (21 measurement tools listed by name, multi-camera, Siemens S7 + UART I/O, JSON recipes per product, NOK image archive, daily logs + SQLite, Demo mode without hardware, TR/EN UI); Architecture (mermaid: App → Core ← Camera, Io); Quick start (`dotnet run --project src/MYG.VisionQC.App`, default Demo mode, admin password 1234 — change it); Screenshots section with `docs/img/operator.png`, `docs/img/settings.png` placeholders; Roadmap (Modbus TCP, Omron/Delta PLC, GigE cameras, AI anomaly detection); Contact: MYG Tech.
No build needed beyond `dotnet build` sanity.
