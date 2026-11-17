model: sonnet
max_turns: 30
# T06 Measurements C — distances & helpers
SPEC: S4 rows GapRunL, GapRunR, VerticalGapMm, NotchLength, BottomProbe, Difference.
Files: `src/MYG.VisionQC.Core/Measurements/DistanceMeasurements.cs`, `tests/MYG.VisionQC.Tests/DistanceMeasurementTests.cs`.
Params parsed invariant-culture with SPEC defaults when missing. Difference reads ctx.Previous by ROI name; missing → fail with Text. Tests with synthetic images for each.
