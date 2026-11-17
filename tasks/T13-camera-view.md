model: sonnet
max_turns: 35
# T13 Camera view + ROI overlay/editor
SPEC: S5 camera view & ROI edit. Files: `src/MYG.VisionQC.App/Controls/{CameraView.xaml,CameraView.xaml.cs,RoiAdorner.cs,GrayImageConverter.cs}`, edit `MainWindow.xaml` only to place `CameraView` into CameraHost.
- Render latest frame (WriteableBitmap, Rgb if available) scaled Uniform; draw ROI rectangles (Ok green / Nok red / idle blue), name + last value label, overlay primitives from results (translate ROI→image→screen).
- `IsEditMode` DP: select ROI by click, drag to move, 8 handles resize, min 8 px, clamp to image; raises `RoiChanged`. Mouse position in image px shown bottom-left (as old app).
- Throttle redraw to 20 fps.
