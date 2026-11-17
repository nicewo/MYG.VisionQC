model: haiku
max_turns: 40
# T14 Settings window
SPEC: S5 Settings, S2, S3. Files: `src/MYG.VisionQC.App/{SettingsWindow.xaml,SettingsWindow.xaml.cs,PasswordDialog.xaml,PasswordDialog.xaml.cs,ViewModels/SettingsViewModel.cs}`.
- Password dialog (PasswordHasher.Verify) before opening. Tabs exactly as SPEC S5. ROIs tab hosts a `CameraView` with IsEditMode=true bound to selected ROI; DataGrid columns Name, Camera, Function(ComboBox of enum), Threshold, Min, Max, StopOnFail, X,Y,W,H; params editor = key/value DataGrid.
- PLC/UART tabs: Connect/Disconnect/Test buttons call IoManager; live bit checkboxes.
- Results tab: last 50 rows from ResultLogger (add `GetRecent(int)` there if missing — allowed file edit), Open log file button.
- Save writes settings.json + recipe json and tells engine to reload.
