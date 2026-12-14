model: sonnet
max_turns: 50
# T23 Rebuild operator screen to old layout (modern look)
Read `docs/UI.md` sections "Palette & type" and U1 fully. If `docs/img/old-operator.png` exists, look at it.
Files: `src/MYG.VisionQC.App/{MainWindow.xaml,MainWindow.xaml.cs,ViewModels/MainViewModel.cs,Themes/Dark.xaml,Loc.cs}`, `src/MYG.VisionQC.Core/Models/AppSettings.cs` (add `Branding { Email, Website }`), `src/MYG.VisionQC.App/Controls/CameraView.xaml(.cs)` only for: border colour binding + Test Görseli image source. Read other App files only to keep existing bindings working.
- Rewrite MainWindow.xaml to exactly the 5 rows of U1. Keep all existing engine/camera/IO wiring and key bindings; remove the operator "ROI Düzenle" toggle (edit mode now driven by Settings window).
- Status colour → banner text colour AND scene frame border (10 px). Add Busy (blue) for İŞLEM BAŞLADI / TARANIYOR / BEKLENİYOR.
- Test Görseli/Canlı: MainViewModel.TestImage (GrayImage?) — when set, CameraView shows it and InspectionEngine uses it: add `Func<int,ICameraSource>` wrapper `StillImageCameraSource` in `src/MYG.VisionQC.Camera/StillImageCameraSource.cs` (allowed new file) that returns the still image on GrabFreshAsync.
- Cycle time: measure in MainViewModel from Started → Ok/Nok.
- All texts via Loc. Build + test.

## Must keep (added 2026-12-14 — do NOT remove or rewrite)
- `Program.cs` (Velopack `VelopackApp.Build().Run()` entry point) and `Services/UpdateService.cs`: untouched.
- `App.xaml.cs`: `_updates` / `UpdateService` check in `MainWindow.ContentRendered`, `TryLoadAppIcon()`, `mainWindow.Icon = TryLoadAppIcon()`, and all existing try/catch blocks stay as they are.
- `MainWindow.xaml.cs`: F2 → `PromptAdminPassword()` → `OpenSettings()` is already wired (stub is gone). Keep `OpenSettings()` with `_createSettingsViewModel()` factory, `window.Icon = App.TryLoadAppIcon()` and its try/catch that keeps the app alive on settings errors.
- No XAML pack-URI for the window icon (it crashed before); icon is set from code only.

