model: sonnet
max_turns: 40
# T18 Finish startup wiring (T15 leftovers)
SPEC: S1 step 1, S3 ActiveRecipe/CameraMode, S5 Operator. Files: `src/MYG.VisionQC.Core/Models/AppSettings.cs`, `src/MYG.VisionQC.App/App.xaml.cs`, `src/MYG.VisionQC.App/MainWindow.xaml`, `src/MYG.VisionQC.App/MainWindow.xaml.cs`, `src/MYG.VisionQC.App/ViewModels/MainViewModel.cs` (+ read `src/MYG.VisionQC.Camera/CameraManager.cs`, `src/MYG.VisionQC.Core/Storage/JsonStore.cs` only).
Known gaps to fix:
1. `AppSettings.ActiveRecipe` default is "default" but shipped recipe is `recipes/Demo.json` → default must be "Demo".
2. Recipe fallback: if active recipe file missing or has 0 cameras → load "Demo"; if that is missing too, create an in-memory recipe with camera 0 and no ROIs (app must still open).
3. Cameras are never started: in `OnStartup` call `CameraManager.StartAllAsync()` (fire-and-forget with try/catch → status text), before `MainWindow.Show()`.
4. Live view: subscribe each camera's `FrameArrived` → CameraView shows the active camera (clock click toggles camera, SPEC S5); engine `RoiResultProduced` → overlay.
5. Admin "Photo" button (visible only after admin password in this session): saves current frame of active camera to `captures/yyyyMMdd_HHmmss_cam{n}.png`. Add `Task<GrayImage?> GetLatestFrame()` usage via `ICameraSource.GrabFreshAsync` with 2 s timeout.
Run `dotnet build`. Do not touch other files.
