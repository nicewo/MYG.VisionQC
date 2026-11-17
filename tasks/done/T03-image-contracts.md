model: haiku
max_turns: 20
# T03 Image & measurement contracts
Files: `src/MYG.VisionQC.Core/Imaging/{GrayImage.cs,Overlay.cs}`, `src/MYG.VisionQC.Core/Measurements/{IMeasurement.cs,MeasurementResult.cs,MeasurementContext.cs,MeasurementRegistry.cs}`.
- `GrayImage(int Width,int Height, byte[] Pixels, byte[]? Rgb=null)`; `this[x,y]`; `Crop(x,y,w,h)` (clamped, copies Rgb too); `IsDark(x,y,thr)`; static `FromRgb24(w,h,byte[] rgb)`.
- Overlay primitives (record types): `OLine(x1,y1,x2,y2,color)`, `OPoint(x,y,color)`, `OText(x,y,text,color)`; colors enum Ok, Nok, Info, Edge. Coordinates in ROI space.
- `MeasurementResult { int Value; int? Value2; bool Pass; string? Text; List<object> Overlay; }` + `Evaluate(min,max)` helper.
- `MeasurementContext { Roi Roi; IReadOnlyDictionary<string,MeasurementResult> Previous; }`.
- `IMeasurement { MeasurementFunction Function {get;} MeasurementResult Run(GrayImage crop, MeasurementContext ctx); }`
- `MeasurementRegistry` resolves by enum from an IEnumerable<IMeasurement> (DI friendly) + static `CreateDefault()` that reflects all IMeasurement types in Core. Functions handled by engine (ExternalQr, ButtonWait) have no IMeasurement.
