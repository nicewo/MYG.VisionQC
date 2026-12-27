# MYG.VisionQC — UI Specification (replaces SPEC S5)
Goal: **old station layout, modern look.** Operators already know this screen; positions, order and behaviour stay. Only styling is modernised.
Reference canvas 1280×1024 (old). Build with proportional Grid rows/columns so it scales to 1920×1080 and 1280×1024 alike. No overlapping free-floating controls.

## Palette & type
- Header/footer band: navy `#1B2735` (old identity). Page background: anthracite `#1E1F24`. Cards: `#262833`, 8 px radius, 1 px `#33364A` border.
- Accent electric blue `#2D8CFF` (focus, selected tab, primary buttons). Ready orange `#FF9600` (old value). OK green `#2ECC71`. NOK red `#E74C3C`. Muted text `#8A90A6`.
- Font Segoe UI (Semibold for headings). Subtle hover states, no gradients, no shadows heavier than 4 px blur.

## U1. Operator window (MainWindow) — borderless, maximised, draggable by header
Rows top→bottom (old pixel heights → use star/fixed ratios):
1. **Header band 140 px**, navy:
   - Left (x≈7, centred vertically, 280×60): **MYG Tech logo**. Clicking it = START (old behaviour).
   - Centre: **product name** (active recipe display name), white, 25 pt → scale with Viewbox, max 1 line.
   - Right (280×118 box): **customer logo slot** — shows `branding/customer.png` if it exists, else empty. (Integrator use: each customer sees own logo.)
2. **Status banner 85 px**: full width, centred text 40 pt Semibold. Text colour = state colour (Ready orange, Ok green, Nok/NoPart red, Busy blue). Background page colour (not a coloured block).
   - Right side of banner, stacked vertically, admin-only (visible after F2 password this session), small 75×23 ghost buttons: **Fotoğraf** (save frame), **Test Görseli** (pick PNG → camera view shows it and cycles run on it instead of live camera), **Canlı** (back to live camera).
3. **Scene panel** (old 1260×720 at x=7,y=242): a frame whose **border colour is the status colour** (10 px, rounded 8) — this coloured frame is the operator's main at-a-glance signal. Inside: black camera image, `Stretch=Uniform`, ROI rectangles + values overlay (CameraView). No other controls inside.
4. **Status strip 32 px** (page colour), single line, small 10 pt:
   - left: QR text (`QR: …`, muted) and under/next to it connection status (`Çıkış cihazı bağlanamadı (UART/PLC)` red, or green dot + "PLC bağlı"/"UART bağlı").
   - centre: cycle time `İşlem: 734 ms` (muted) and NotchLength text `Sağ kol: 116.0 - Sol kol: 115.8` bold, auto-hide after 10 s.
   - right: date-time `dd.MM.yyyy HH:mm:ss`; click = switch active camera (old behaviour); show `Kamera 1/2` next to it when >1 camera.
5. **Footer band 30 px**, navy, 12 pt white: left company e-mail, centre `© {year} MYG Tech — Tüm hakları saklıdır.`, right website. E-mail/website come from settings `Branding` (empty → hidden).
- Keys: Space start, R reset, F2 settings (password), F11 toggle fullscreen, Esc does nothing (protect operators).
- Remove anything not listed here from the operator screen (e.g. a "ROI Düzenle" toggle).

## U2. Settings window — 1185×530 (min), resizable, centred, borderless with 35 px header "AYARLAR" (navy, draggable) and **Kapat** button right
Non-modal: operator window stays visible behind it so ROIs can be picked on the live image.
Tabs (top, accent underline for selected), in this order:

### U2.1 "Kameralar" — inner tabs "Kamera 1", "Kamera 2"… plus "+" tab (add camera)
Per camera tab:
- Top card (one row): camera device ComboBox (from CameraProbe, shows index+name) · resolution ComboBox (640×480, 800×600, 1280×720, 1280×960, 1920×1080) · **Kamera Ayarları** (opens driver property dialog: OpenCV `CAP_PROP_SETTINGS`=1 on DSHOW) · **Ayar Al** (read exposure/gain/focus/white balance from camera into recipe) · **Ayar Ver** (apply recipe values to camera; Shift+click = apply to all cameras) · **Add** (new ROI at image centre 100×100).
- Below: vertical scroll list of **ROI row cards** (old 532×55 rows, modern card), one per ROI of this camera, in recipe order:
  - Line 1: `No` (1-based) · **RST** CheckBox (= StopOnFail inverted: checked = auto reset on fail, old meaning) · **Parça adı** TextBox (= Roi.Name, shown in NOK banner) · function-specific param fields inline (only those the function needs: Qr/ExternalQr → "Aranan", NotchLength → "Baz mm", "µm/px", VerticalGapMm → "Ref mm","Ofset px","px/mm", Difference → "A","B" ROI pickers, ReferenceAlign → "Ref Y1","Ref Y2" + **Öğret** button = store current found points) · **X** delete (top-right, confirm).
  - Line 2: **AL** button · 7 NumericUpDowns with small labels above: X, Y, Width, Height, Min-Ofset, Max-Ofset, Thrs · **Fonksiyon** ComboBox (Turkish display names, see U4) · live value badge `Gelen: 123` coloured ok/nok after each cycle.
  - Up/Down reorder via drag handle at card left.
- **AL behaviour (old, keep exactly):** click AL → ROI centre follows mouse over the operator window's camera image (ROI X/Y = mouse − W/2,H/2, clamped ≥0); click on the image → fixes position, stops following. Esc cancels (restores old X/Y). While settings is open the operator CameraView shows all ROIs of the selected camera with numbers; selected ROI highlighted blue; drag-move and 8-handle resize also allowed (modern extra), both write back to the numerics live.

### U2.2 "Genel Ayarlar"
Left column cards:
- **Ürün**: recipe ComboBox + Yeni / Kopyala / Sil · Ürün adı (display name) · Varsayılan Thrs · Kamera modu (Gerçek / Demo) · Dil (TR/EN) · Yönetici şifresi (isteğe bağlı: belirle / kaldır).
- **Marka**: E-posta, Web sitesi, Müşteri logosu seç (copies to `branding/customer.png`).
Right column cards:
- **Gecikmeler** (ms, NumericUpDown, old labels in Turkish with tooltip of meaning): Tarama öncesi (PreScanMs) · Çekim bekleme (CaptureSettleMs) · Adım arası (ScanStepMs) · Sonuç (ResultMs) · Kaşe öncesi (OkBeforeStampMs) · Kaşe süresi (StampHoldMs) · Kaşe sonrası (AfterStampMs) · Hata bekleme (NokHoldMs) · Harici QR zaman aşımı sn (ExternalQrTimeoutS).
- **UART Test**: Send TextBox + **Gönder** (text, or hex if starts with 0x) · Receive log (last 50 timestamped lines).

### U2.3 "PLC / UART Ayarları"
Two cards side by side + bottom bar:
- **PLC (Siemens S7)**: [✓] PLC Aktif · IP · Rack · Slot · DB · **Bağlan / Bağlantıyı Kes** · status dot · bit map: Lamba, Piston, Kaşe, OK(Aux) (out byte bits) · Buton, Reset (in byte bits) · live LEDs for those 6 bits (200 ms refresh while tab visible).
- **UART**: [✓] UART Aktif · COM (ComboBox of available ports, refresh button) · Baud · bit map Lamba, Piston, Kaşe, OK(Aux) · Buton char, Reset char · live LEDs.
- Bottom bar: muted note "UART veya PLC ayarlarında değişiklik yaptıktan sonra KAYDET'e basmayı unutmayın." + **KAYDET** (accent, right).

### U2.4 "Tarama Sonuçları" — inner tabs
- **Son Taramalar**: DataGrid last 50: Id, Zaman, Kamera, Dik. No (ROI no), Parça adı, Hata (✓/✗ coloured), Min Ofset, Gelen, Max Ofset. Auto-refresh after each cycle.
- **Tüm Taramalar**: date picker + **Dosya Aç** (open a daily log) → same grid columns; path label; counters OK / NOK / NOK % for the day.

### U2.5 "Hata Ekranı"
Read-only monospace log of exceptions & device errors (last 500, newest first) + **Kopyala** + **Temizle**.

## U4. Function display names (ComboBox, TR / EN)
DarkCount Siyah Say · BrightCount Beyaz Say · RedCount Kırmızı Say · MaxBrightRun Maks Genişlik · LeftEdgeRun Sol Konum Kontrol · TopEdgeRun Üst Konum Kontrol · EdgeAngleH Açı Hesapla Yatay · EdgeAngleV Açı Hesapla Dikey · TiltX100 Eğim Açısı (x100) · ReferenceAlign Çizgi İle Lokasyon Bul · NotchLength Kol Uzunluğu · BottomProbe Alttan Uzat · VerticalGapMm Dik İki Siyah Arası Mesafe · GapRunR R Yatay İki Siyah Arası Mesafe · GapRunL L Yatay İki Siyah Arası Mesafe · SideAngleL L Dikey Açı Ölçme · SideAngleR R Dikey Açı Ölçme · Difference İki Ölçüm Arası Fark · Qr QR Oku · ButtonWait Buton Bekle · ExternalQr Harici QR Oku
(order = old list order; keep enum values unchanged, only display order/names.)
