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
- ❌ TODO: `MainWindow.OpenSettingsStub` is still a stub — nothing opens `SettingsWindow.OpenWithPassword`, so the Settings tabs are unreachable from F2.
- ✅ Results: last-50 table + open log file.
- ✅ Theme colours #1E1F24, #2D8CFF, #FF8A00, #2ECC71, #E74C3C in `Themes/Dark.xaml`.

## Brand-name sweep
- ✅ No hits in source/docs. Only hits are the rule lists themselves in `CLAUDE.md` and `tasks/T20-review.md` (kept: they define the rule).
