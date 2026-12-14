model: sonnet
max_turns: 70
# T24 Rebuild Settings window to old structure (modern look)
Read `docs/UI.md` "Palette & type", U2 (all), U4. Files: `src/MYG.VisionQC.App/{SettingsWindow.xaml,SettingsWindow.xaml.cs,ViewModels/SettingsViewModel.cs,Loc.cs}`, new `src/MYG.VisionQC.App/Controls/{RoiRowCard.xaml,RoiRowCard.xaml.cs,StatusLed.xaml,StatusLed.xaml.cs}`, new `src/MYG.VisionQC.App/ViewModels/{RoiRowViewModel.cs,CameraTabViewModel.cs}`, new `src/MYG.VisionQC.App/Services/{RoiPickService.cs,ErrorLogSink.cs}`, `src/MYG.VisionQC.Camera/OpenCvCameraSource.cs` (add ShowDriverSettings(), Read/ApplyProperties()), `src/MYG.VisionQC.Core/Models/Recipe.cs` (camera props: Exposure, Gain, Focus, WhiteBalance nullable), `src/MYG.VisionQC.App/MainWindow.xaml.cs` (only to host RoiPickService + edit-mode overlay, and in `OpenSettings()` change `ShowDialog()` → non-modal `Show()` with a single-instance guard: if already open, `Activate()` it).
- Window: non-modal, borderless 35 px header + Kapat, min 1185×530, tabs in U2 order with exact contents.
- RoiRowCard: two lines exactly as U2.1, inline params per function, RST = !StopOnFail, live "Gelen" badge from engine RoiResultProduced.
- RoiPickService: AL follow-mouse / click-to-fix / Esc-cancel on operator CameraView (map screen→image px), plus existing drag/resize; all edits update the row numerics live.
- Function ComboBox uses U4 order and display names (TR/EN) bound to existing enum.
- PLC/UART tab, Genel tab (Gecikmeler, UART Test, Ürün/Marka), Tarama Sonuçları (Son/Tüm + counters), Hata Ekranı (ErrorLogSink fed by a static `AppErrors.Add(string)` called from existing catch blocks in App/IoManager status changes — only add calls, no refactor).
- Current `SettingsWindow.xaml` already has the 2026-12-14 dark restyle (TextBox/ComboBox height 34, font 14, tab styles): start from it, keep those styles, restructure contents to U2.
- Reuse existing SettingsViewModel save/load logic; delete UI that UI.md doesn't list. Build + test.

## Must keep (added 2026-12-14 — do NOT remove or rewrite)
- `Program.cs` (Velopack `VelopackApp.Build().Run()` entry point) and `Services/UpdateService.cs`: untouched.
- `App.xaml.cs`: `_updates` / `UpdateService` check in `MainWindow.ContentRendered`, `TryLoadAppIcon()`, `mainWindow.Icon = TryLoadAppIcon()`, and all existing try/catch blocks stay as they are.
- `MainWindow.xaml.cs`: F2 → `PromptAdminPassword()` → `OpenSettings()` is already wired (stub is gone). Keep `OpenSettings()` with `_createSettingsViewModel()` factory, `window.Icon = App.TryLoadAppIcon()` and its try/catch that keeps the app alive on settings errors.
- No XAML pack-URI for the window icon (it crashed before); icon is set from code only.
