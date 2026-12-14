# SPEC compliance review (T20)

Legend: ✅ ok · ❌ deviation · TODO = left for a later task

## S1 Operator cycle
- ✅ Banner texts in `InspectionEngine` consts + `Loc` (TR/EN); colours in `MainViewModel`: Ready=orange, Ok=green, Nok/NoPart=red.
- ✅ 1. Start: S7 `StartBit` rising edge, UART '1', Space (`KeyboardScannerInput`), logo click (`MainWindow.Logo_MouseLeftButtonDown`).
- ✅ 2. Outputs (1,1,0,0) then `PreScanMs`.
- ✅ 3. Camera order = recipe cameras then ROI order; `CaptureSettleMs` before fresh grab, crop, measure, `ScanStepMs`; `RoiResultProduced` drives live overlay.
- ✅ 4. NOK banner "`<names>` HATASI" red, `NokHoldMs`; auto reset if any failed ROI has `StopOnFail=false`, else held until Reset. (Also writes safe outputs on NOK — not in SPEC, harmless.)
- ✅ 5. OK: `OkBeforeStampMs` → (1,1,1,1) → `StampHoldMs` → (1,1,0,0) → `AfterStampMs` → HAZIR.
- ✅ 6. `ResultLogger`: `logs/yyyy-MM-dd.txt` (cam, roi, value, min, max, pass, ms), `results.db`, `nok/yyyy-MM-dd/HHmmss_cam{n}.png`.
- ✅ 7. Reset (S7 ResetBit, UART '2', R key) cancels cycle → outputs (1,0,0,0) → HAZIR.
- ✅ 8. `io.status.disconnected` = "Çıkış cihazı bağlanamadı (UART/PLC)", red line; `IoManager.ReconnectInterval` = 2 s.

## S3 AppSettings defaults
- ✅ Delays: 300/120/20/50/200/500/300/1500/10.
- ✅ Uart: COM1, 9600, bits 0..3; one byte via `OutputBitMap.ToByte`; '1' start / '2' reset.
- ✅ Plc: 127.0.0.1, rack 0, slot 1, DB1, OutByte 0, InByte 0, Start 0, Reset 1; `PollIntervalMs = 100`.
- ✅ `AdminPasswordHash` SHA256 (default "1234"), Language "tr", ActiveRecipe, CameraMode (Demo default).

## S4 Measurements
- ✅ DarkCount — gray < Threshold.
- ✅ BrightCount — gray >= Threshold.
- ✅ RedCount — R>Thr, R>G+30, R>B+30 on `Rgb`; 0 + text when no colour data.
- ✅ MaxBrightRun.
- ✅ LeftEdgeRun — middle row, run from x=0.
- ✅ TopEdgeRun — middle column, run from y=0.
- ✅ EdgeAngleH — xL=10, xR=W-10, formula matches.
- ✅ EdgeAngleV — yT=10, yB=H-10, formula matches.
- ✅ TiltX100 — rows H/3, 2H/3, dy=H/3, abs(round(asin(dx/hyp)°·100)).
- ✅ SideAngleL/R — rows H/4, 3H/4, dy=H/2, L scans from right, R from left.
- ✅ GapRunL/R — first dark y on right/left column, bright count on y+5 from that side.
- ✅ VerticalGapMm — defaults RefMm=198, OffsetPx=32, PxPerMm=4.41; value rounded to int mm.
- ✅ NotchLength — 15 rows / 30 px confirm / from y=10 / 14 px probe; µm formula; "Sol/Sağ kol: x.x mm" shown 10 s (`MainViewModel`).
- ✅ BottomProbe — W/3, 2W/3 bottom-up, Value/Value2, always pass.
- ✅ Difference — |A−B| from earlier ROIs.
- ✅ ReferenceAlign — Pass=false + Text "referans bulunamadı" when an edge is not found (SPEC updated to match; pinned by `ReferenceAlignTests.NoDarkPixel_Fails`). Transform/shift of later ROIs on same camera + clamp ✅.
- ✅ Qr — binarise with Threshold, ZXing QR+DataMatrix+Code128, pass if contains Expected, text shown.
- ✅ ExternalQr — `ExternalQrTimeoutS`, >20 wrong lines fail, BEKLENİYOR, Aux=1 while waiting.
- ✅ ButtonWait — BEKLENİYOR, Lamp/Piston/Aux=1, timeout = Threshold s.

## S5 Screens
- ✅ Operator: borderless, maximized, drag via top bar; logo + product + clock; clock click toggles camera; banner; QR line; status line; footer "© MYG Tech".
- ❌→✅ Admin "Photo" button text was hardcoded English → now `Loc` key `ui.photo` (fixed).
- ✅ Admin-only "ROI Düzenle" toggle on operator screen → `CameraView.IsEditMode`; toggle-off asks to save to the active recipe (No restores the geometry snapshot; not allowed while a cycle runs).
- ✅ Settings tabs General/ROIs/Cameras/PLC/UART/Results exist, password-protected.
- ✅ PLC tab: Connect + Test + Disconnect (pauses auto-reconnect until Connect) and live bit view (Lamp/Piston/Stamp/Aux, Start/Reset), 200 ms while the tab is visible.
- ✅ UART tab: Send box (text or HEX) + Receive log (last 50 timestamped lines, newest first).
- ❌→✅ F2 + admin password now opens `SettingsWindow` (ViewModel via DI factory `Func<SettingsViewModel>`, fresh per opening).
- ✅ Results: last-50 table + open log file.
- ✅ Theme colours #1E1F24, #2D8CFF, #FF8A00, #2ECC71, #E74C3C in `Themes/Dark.xaml`.

## Brand-name sweep
- ✅ No hits in source/docs. Only hits are the rule lists themselves in `CLAUDE.md` and `tasks/T20-review.md` (kept: they define the rule).

## UI review (T25)
Checked by reading XAML/ViewModels against `docs/UI.md`; the app was not run, so layout, scaling and camera behaviour are not verified on screen. Where this differs from the "S5 Screens" section above, this section is current.

### U1 Operator window
- ✅ Borderless, maximised, draggable by header; proportional rows 140/85/737/32/30.
- ✅ 1. Header: MYG logo 280×60 (click = start), product name in Viewbox, customer logo 280×118 from `branding/customer.png`.
- ✅ 2. Banner: 53.3 px (40 pt) SemiBold, state colour; admin-only Fotoğraf / Test Görseli / Canlı 75×23.
- ❌→✅ 3. Scene frame (10 px, radius 8, status colour) was ok; the x/y mouse readout showed on the operator screen → now only in ROI edit mode.
- ❌→✅ 4. Status strip: notch text showed one arm with a fixed "Sol/Sağ kol" prefix → now all NotchLength ROIs of the cycle as `name: value - name: value` (assumes Parça adı names the arm). QR, connection, cycle time, clock/camera switch ok.
- ✅ 5. Footer: e-mail / © / website, empty values not shown.
- ✅ Keys: Space, R, F2 (password, once per session), F11; Esc only cancels a pending AL. No "ROI Düzenle" toggle.

### U2 Settings window
- ✅ Window: 1185×530 min, resizable, centred, non-modal, 35 px "AYARLAR" header with Kapat; tabs in order with accent underline.
- ✅ U2.1 Kameralar: camera tabs + "+", top card, two-line ROI cards with per-function params, drag reorder, AL / Esc / drag / resize (selected ROI: thicker blue + handles). Device list shows index and "Kamera n", not driver names.
- ❌→✅ U2.1 Min-Ofset / Max-Ofset labels hardcoded → `Loc`.
- ❌→✅ U2.2 Genel: camera mode showed `Real` → Gerçek / Demo; language showed `tr`/`en` → TR / EN. Ürün, Marka, Gecikmeler, UART Test ok.
- ❌→✅ U2.3 PLC/UART: PLC field order now IP · Rack · Slot · DB. Note + KAYDET, bit maps, LEDs ok.
- ❌ U2.3 Buton char / Reset char are read-only (fixed protocol '1' / '2'), not configurable. Not changed (needs Io/settings work).
- ❌→✅ U2.4 Tarama Sonuçları: Min/Max Ofset headers hardcoded → `Loc`. Columns, tabs, counters ok.
- ✅ U2.5 Hata Ekranı: monospace, newest first, max 500, Kopyala / Temizle.

### U4 Function names
- ✅ TR names and order match; enum values unchanged; EN names present.

### Loc
- ✅ Keys used by the App have TR+EN (manual check). Added `ui.settings_failed`, `set.cameramode.real`, `set.roi.min/max`, `set.col.min/max`; removed unused `ui.notch_arm`.
- ❌ Update-available dialog in `App.xaml.cs` is hardcoded Turkish. Left as is (T23/T24 "Must keep").
- ❌ Operator-screen static labels do not refresh after a language change until restart. Not changed.

### Must keep (T23/T24)
- ✅ `Program.cs` Velopack entry, `UpdateService` check in `App.xaml.cs` `ContentRendered`, `TryLoadAppIcon` on main and settings windows, F2 → `OpenSettings` with try/catch (only its message texts moved to `Loc`).

### Build / test
- ✅ `dotnet build`: 0 errors, 2 existing test-project warnings. `dotnet test`: 87/87 passed.
