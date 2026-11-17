model: sonnet
max_turns: 40
# T22 Close REVIEW.md TODOs
Read `docs/REVIEW.md` TODO lines and SPEC S4 ReferenceAlign row, S5. Files: `src/MYG.VisionQC.Core/Measurements/ReferenceAlignMeasurement.cs`, `tests/MYG.VisionQC.Tests/ReferenceAlignTests.cs`, `src/MYG.VisionQC.App/{MainWindow.xaml,MainWindow.xaml.cs,SettingsWindow.xaml,SettingsWindow.xaml.cs,ViewModels/SettingsViewModel.cs,ViewModels/MainViewModel.cs,Loc.cs}`, `docs/REVIEW.md`.
1. ReferenceAlign: match updated SPEC (missing edge → Pass=false, Text "referans bulunamadı"); keep/adjust test.
2. Operator screen admin-only "ROI Düzenle" toggle → `CameraView.IsEditMode`; changes saved to active recipe on toggle-off (confirm dialog).
3. PLC tab: Disconnect button + live bit view (Lamp/Piston/Stamp/Aux outputs, Start/Reset inputs) refreshed 200 ms while tab visible.
4. UART tab: Send box (hex or text) + Receive log (last 50 lines, timestamped) using UartDevice.
5. All new strings via Loc (TR+EN). Mark items ✅ in REVIEW.md. Build + test.
