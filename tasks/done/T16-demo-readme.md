model: haiku
max_turns: 30
# T16 Demo data + README
Files: `samples/Demo/cam0/*.png` (generate 3 synthetic 640x480 images with a dark part shape + QR "MYG-001" via a small C# script in `tools/SampleGen/` console project, run it), `recipes/Demo.json` (5 ROIs: DarkCount, EdgeAngleH, GapRunL, Qr Expected=001, Difference), `README.md`, `LICENSE` (MIT, "MYG Tech — Muhammed Gültekin").
README (English): one-paragraph pitch, features list (21 measurement tools, multi-camera, Siemens S7 + UART I/O, recipes, NOK archive, demo mode), architecture diagram (mermaid), quick start (`dotnet run --project src/MYG.VisionQC.App` → Demo mode), screenshots section with `docs/img/` placeholders, roadmap (Modbus TCP, Omron/Delta, AI anomaly detection). Do not add tools/SampleGen to sln.
