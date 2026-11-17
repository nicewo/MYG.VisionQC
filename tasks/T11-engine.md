model: sonnet
max_turns: 40
# T11 Inspection engine
SPEC: S1 (all), S4 rows ReferenceAlign/ExternalQr/ButtonWait engine behaviour.
Files: `src/MYG.VisionQC.Core/Engine/{InspectionEngine.cs,EngineState.cs,CycleResult.cs,ResultLogger.cs,IExternalInput.cs}`, `tests/MYG.VisionQC.Tests/EngineTests.cs`.
- Read contracts: Core Models, Measurements, Camera/ICameraSource.cs, Io/*.cs only.
- `InspectionEngine(Func<int,ICameraSource>, IOutputDevice, MeasurementRegistry, AppSettings, IExternalInput, ResultLogger, TimeProvider)`; `Recipe` property; `State` + `BannerText` + `StateChanged` event; `RoiResultProduced` event (roi, crop, result) for live overlay; `StartAsync()`, `Reset()`; ignores start while running; CancellationToken based abort.
- ReferenceAlign payload shifts later ROIs of same camera for this cycle only.
- `IExternalInput`: start/reset events + `Task<string?> ReadScannerLineAsync(TimeSpan, CancellationToken)`.
- ResultLogger: daily txt + SQLite (Microsoft.Data.Sqlite — add package to Core) + NOK png via injected `Action<GrayImage,string>` saver.
- Tests (all delays 0, fake camera, fake output recording writes): all-pass → outputs sequence ends with Stamp pulse; one fail StopOnFail=false → auto back to Ready; StopOnFail=true → stays Nok until Reset; Difference uses previous; Reset aborts.
