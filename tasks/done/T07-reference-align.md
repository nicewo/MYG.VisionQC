model: sonnet
max_turns: 25
# T07 ReferenceAlign + transform
SPEC: S4 row ReferenceAlign.
Files: `src/MYG.VisionQC.Core/Measurements/ReferenceAlignMeasurement.cs`, `src/MYG.VisionQC.Core/Imaging/SimilarityTransform.cs`, `tests/MYG.VisionQC.Tests/ReferenceAlignTests.cs`.
- `SimilarityTransform.FromPointPairs(a1,b1,a2,b2)` (rotation+uniform scale+translation), `Apply(PointF)`. Points as `(double X,double Y)` record `Pt`.
- Measurement returns found y's in Value/Value2 and the transform in a new `object? Payload` property (add it to `Measurements/MeasurementResult.cs`). Always Pass=true unless points not found.
- Tests: pure translation, 5° rotation → transformed ROI corner within 1 px.
