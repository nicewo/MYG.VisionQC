model: sonnet
max_turns: 30
# T09 Camera layer
SPEC: S1 step 3, S3 CameraMode. Files: `src/MYG.VisionQC.Core/Camera/ICameraSource.cs` (interface lives in Core: `int Index; bool IsRunning; Task StartAsync(); Task StopAsync(); Task<GrayImage> GrabFreshAsync(CancellationToken); event EventHandler<GrayImage> FrameArrived;`), `src/MYG.VisionQC.Camera/{OpenCvCameraSource.cs,DemoCameraSource.cs,CameraManager.cs,CameraProbe.cs}`.
- OpenCv: VideoCapture(index, DSHOW), background thread, keep latest frame (with Rgb), set width/height/exposure. GrabFresh = wait for next frame after call (timeout 2 s → throw TimeoutException).
- Demo: cycles PNGs from folder (OpenCvSharp ImRead), ~10 fps, so the app runs with no hardware.
- CameraProbe.List(): try indices 0..5, return working ones.
- CameraManager: builds sources from Recipe.Cameras + CameraMode, Start/Stop all, Get(index). Build only (no tests).
