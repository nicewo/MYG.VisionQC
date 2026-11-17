model: haiku
max_turns: 30
# T15 Wiring & inputs
Files: `src/MYG.VisionQC.App/{ViewModels/MainViewModel.cs,MainWindow.xaml.cs,Services/KeyboardScannerInput.cs,Services/AppBootstrap.cs}`.
- KeyboardScannerInput implements IExternalInput: collects fast keystrokes (<50 ms apart) ending with Enter as scanner lines; Space/R map to start/reset; merges IoManager Start/Reset events.
- AppBootstrap: on startup load settings + active recipe (create `Demo` recipe if none), start cameras + IO, subscribe engine events → MainViewModel/CameraView.
- Admin "Photo" button saves current frame to `captures/`.
- Graceful shutdown: stop engine, outputs all 0, stop cameras.
