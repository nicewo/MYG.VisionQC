# MYG.VisionQC — Behaviour Specification

## S1. Operator cycle (must match old station UX exactly)
States shown in a huge status banner: `HAZIR` (ready, orange) → `İŞLEM BAŞLADI` → `TARANIYOR` → `ONAYLANDI` (green) or `<ROI names> HATASI` (red) → back to `HAZIR`. Waiting steps show `BEKLENİYOR`. No-part alarm: `PARÇA BULUNAMADI`.

1. Start trigger: operator button from PLC input bit, UART input, or keyboard (Space) / on-screen logo click.
2. Prepare: outputs Lamp=1, Piston=1, Stamp=0, Aux=0. Wait `Delays.PreScanMs`.
3. For each camera (in order) → for each ROI belonging to that camera (recipe order): grab fresh frame (wait `CaptureSettleMs`), crop ROI, run its measurement, store result, wait `ScanStepMs`. Overlay drawn live.
4. If any ROI failed: banner = failed ROI names + "HATASI", red; hold `NokHoldMs`. If any failed ROI has `StopOnFail=false` → auto reset after hold; else stay red until Reset button.
5. If all passed: banner `ONAYLANDI`; wait `OkBeforeStampMs`; outputs Lamp,Piston,Stamp,Aux = 1; hold `StampHoldMs`; Stamp=0, Aux=0; wait `AfterStampMs`; → HAZIR.
6. Every cycle appends to daily log `logs/yyyy-MM-dd.txt` (camera, roi, value, min, max, pass, ms) and SQLite `results.db`. Save NOK frames to `nok/yyyy-MM-dd/HHmmss_cam{n}.png`.
7. Reset trigger (PLC/UART/R key) → abort cycle, outputs safe (all 0 except Lamp), → HAZIR.
8. Connection status line: "Çıkış cihazı bağlanamadı (UART/PLC)" in red when configured device down; auto-reconnect every 2 s.

## S2. Recipe (JSON, one file per product, `recipes/<name>.json`)
`Recipe { Name, Cameras[] {Index, Width, Height, Exposure?}, Rois[] }`
`Roi { Name, CameraIndex, X, Y, W, H, Function (enum), Threshold (0-255), Min, Max, StopOnFail, Params: Dictionary<string,string> }`
Pass rule (all numeric functions): `Min <= Value <= Max`.
Active recipe chosen in settings; product name shown on operator screen.

## S3. AppSettings (JSON `settings.json`)
- `Delays`: PreScanMs=300, CaptureSettleMs=120, ScanStepMs=20, ResultMs=50, OkBeforeStampMs=200, StampHoldMs=500, AfterStampMs=300, NokHoldMs=1500, ExternalQrTimeoutS=10
- `Uart { Enabled, Port="COM1", Baud=9600, LampBit=0, PistonBit=1, StampBit=2, AuxBit=3 }` — outputs sent as ONE byte, bit i = output. Incoming bytes: '1' = start, '2' = reset.
- `Plc { Enabled, Ip="127.0.0.1", Rack=0, Slot=1, Db=1, OutByte=0, LampBit, PistonBit, StampBit, AuxBit, InByte=0, StartBit=0, ResetBit=1 }` — S7 via Sharp7; poll inputs every 100 ms.
- `AdminPasswordHash` (SHA256), `Language` (tr/en), `ActiveRecipe`, `CameraMode` (Real|Demo; Demo = images from `samples/<recipe>/cam{n}/*.png` cycled).

## S4. Measurements (pixel class: dark if gray < Threshold else bright)
All work on the ROI crop. Return `Value` (int unless noted) + overlay (lines/points/marks).
| Function | Behaviour |
|---|---|
| DarkCount | number of dark pixels |
| BrightCount | number of bright pixels |
| RedCount | needs colour: count pixels with R>Threshold and R>G+30 and R>B+30 (engine passes RGB crop; GrayImage carries optional Rgb) |
| MaxBrightRun | longest horizontal run of consecutive bright pixels over all rows |
| LeftEdgeRun | on middle row: length of run from x=0 while pixel class == class at x=0 (edge position from left) |
| TopEdgeRun | same on middle column from y=0 |
| EdgeAngleH | columns xL=10, xR=W-10: first dark→bright (top-down) y on each; Value = round(deg(atan(abs(yR-yL)/(xR-xL)))) |
| EdgeAngleV | rows yT=10, yB=H-10: first dark→bright (left→right) x; Value = round(deg(atan(abs(xB-xT)/(yB-yT)))) |
| TiltX100 | rows H/3 and 2H/3: x of last bright pixel before first dark from left; Value = abs(round(deg(asin(dx/hyp))*100)), dx=x2-x1, dy=H/3 |
| SideAngleL / SideAngleR | rows H/4 and 3H/4: first dark x scanning from right (L) / left (R); Value = round(deg(asin(dy/hyp))), dy=H/2 → 90 = vertical |
| GapRunL / GapRunR | find first dark y on rightmost (L) / leftmost (R) column; on row y+5 count bright pixels from that side → Value |
| VerticalGapMm | per column count bright pixels; m=min over columns; Value = RefMm - (m - OffsetPx)/PxPerMm. Params: RefMm=198, OffsetPx=32, PxPerMm=4.41 |
| NotchLength | Params Base (mm), UmPerPx=78. Find left/right part edges from centre outward on first 15 rows (edge confirmed by 30 consecutive bright px outside); then for each side find first row (from y=10) where 14 px next to edge are bright (L) / dark (R) → yL, yR(min). Value = Base*1000 - (yL-yR)*UmPerPx (µm). Display "Sol/Sağ kol: x.x mm" for 10 s |
| BottomProbe | columns W/3, 2W/3 scanning bottom-up: first dark y each. Value = yL, Value2 = yR. Always pass (helper) |
| Difference | Params A, B = ROI names measured earlier in cycle; Value = abs(A.Value - B.Value) |
| ReferenceAlign | columns W/3, 2W/3: first dark y top-down → points P1,P2 (ROI coords → image coords). Params RefY1, RefY2 (taught). Compute similarity transform (rotation+scale+translation) from taught points to found points; engine shifts X,Y of ALL later ROIs on the same camera for this cycle (clamped to image). Pass when both edge points are found; if an edge is missing → Pass=false, Text="referans bulunamadı" (part missing/misplaced must not be aligned to garbage) |
| Qr | binarise with Threshold, decode ZXing (QR + DataMatrix + Code128). Pass if decoded text contains Params.Expected. Show text |
| ExternalQr | wait up to ExternalQrTimeoutS for keyboard-wedge scanner line containing Params.Expected; >20 wrong lines → fail. Banner BEKLENİYOR; Aux=1 while waiting |
| ButtonWait | banner BEKLENİYOR, Lamp/Piston/Aux=1; wait start trigger up to Threshold*1 s (Threshold reused as seconds); timeout → fail |

## S5. Screens
- **Operator (MainWindow, fullscreen, borderless, draggable)**: top bar logo "MYG Tech" + product name + clock; centre camera view (active camera, click clock to toggle camera) with ROI overlays green/red + measured values; huge status banner; QR text line; connection status; footer "© MYG Tech". Admin-only: Photo (save frame), ROI edit.
- **Settings (password)**: tabs General (recipe select/new/copy, delays grid, language, camera mode), ROIs (grid + live preview; drag/resize on image; Add/Remove/Up/Down; function dropdown; params editor), Cameras (index, resolution, apply to all), PLC (fields, Connect/Disconnect, live bit view, Save), UART (port/baud, Send/Receive test, Save), Results (last 50 scans table: Id, Camera, ROI, Value, Min, Max, Pass; open log file).
- Theme: dark anthracite #1E1F24, electric blue #2D8CFF, lightning orange #FF8A00, OK green #2ECC71, NOK red #E74C3C.
