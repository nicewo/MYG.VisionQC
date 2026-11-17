model: haiku
max_turns: 35
# T12 WPF shell + operator screen
SPEC: S5 Operator, theme. Files: `src/MYG.VisionQC.App/{App.xaml,App.xaml.cs,Loc.cs,Themes/Dark.xaml,MainWindow.xaml,MainWindow.xaml.cs,ViewModels/MainViewModel.cs,Assets/myg-logo.png(placeholder: generate simple 256x256 PNG in code at first run if missing)}`.
- Generic Host DI: register settings (JsonStore), RecipeStore, CameraManager, IoManager, MeasurementRegistry.CreateDefault, InspectionEngine, ViewModels.
- `Loc`: static dictionary TR/EN, indexer + `Loc.T("key")`; include all banner texts from SPEC S1.
- MainWindow: borderless fullscreen-ish, drag by top bar, layout per SPEC S5 (camera view placeholder `ContentControl x:Name=CameraHost`). Bind banner text/colour, product name, clock (DispatcherTimer 1 s), QR text, status text.
- Keys: Space start, R reset, F2 settings (open stub window), F11 fullscreen toggle.
