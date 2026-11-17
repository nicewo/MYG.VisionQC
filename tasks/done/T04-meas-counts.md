model: sonnet
max_turns: 30
# T04 Measurements A — counts & edges
SPEC: S4 rows DarkCount, BrightCount, RedCount, MaxBrightRun, LeftEdgeRun, TopEdgeRun.
Files: `src/MYG.VisionQC.Core/Measurements/CountMeasurements.cs` (one sealed class per function), `tests/MYG.VisionQC.Tests/CountMeasurementTests.cs`.
Use contracts from `src/MYG.VisionQC.Core/Measurements/*.cs` and `Imaging/*.cs` (read those only). Overlay: mark scanned row/col and edge point. Tests on synthetic GrayImages (e.g. 20x10, left 7 cols dark) asserting exact values and pass/fail.
