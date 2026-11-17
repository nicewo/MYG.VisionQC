model: sonnet
max_turns: 30
# T05 Measurements B — angles
SPEC: S4 rows EdgeAngleH, EdgeAngleV, TiltX100, SideAngleL, SideAngleR.
Files: `src/MYG.VisionQC.Core/Measurements/AngleMeasurements.cs`, `tests/MYG.VisionQC.Tests/AngleMeasurementTests.cs`.
Read only Core Measurements/Imaging contracts. Guard: no edge found → Pass=false, Text="edge not found". Tests: synthetic images with a straight edge drawn at a known slope (write a small test helper that rasterises a half-plane) → expected angle ±1 (TiltX100 ±100).
