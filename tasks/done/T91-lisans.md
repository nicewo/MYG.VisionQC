---
model: sonnet
max_turns: 25
---
# Lisans ve üçüncü taraf bildirimleri

Amaç: repoda ve kurulan uygulamada lisans durumu açık ve tutarlı olsun.
- Mevcut `LICENSE` (MIT) DEĞİŞMEZ. README "Lisans" bölümü yoksa ekle, varsa MIT ile tutarlı mı bak.
- `THIRD-PARTY-NOTICES.md`: kurulumla dağıtılan paketlerin adı, sürümü, lisansı, bağlantısı. Dosya varsa yalnız eksikleri tamamla. Sürümleri `Directory.Packages.props` / `.csproj` dosyalarından al; test paketleri yazılmaz.
- Bilinen lisanslar (bunları kullan, araştırma yapma): .NET Runtime / WPF / System.* / Microsoft.Data.Sqlite / DocumentFormat.OpenXml / CommunityToolkit.Mvvm / Velopack / QRCoder / PDFsharp-MigraDoc / ClosedXML = MIT; HidSharp / PdfPig / ZXing.Net / Serilog / SQLitePCLRaw = Apache-2.0; SQLite = public domain; Dirkster.AvalonDock = Ms-PL. Listede olmayan bir paketin lisansını UYDURMA: tabloya "doğrulanmadı" yaz ve Remaining'de bildir.
- Lisans dosyası ve `THIRD-PARTY-NOTICES.md` ana uygulama projesinin publish çıktısına kopyalansın (`<None Include=... CopyToPublishDirectory="PreserveNewest" Link=... />`).
- Uygulamada Hakkında penceresi veya sürüm yazan bir ayar alanı varsa oraya tek satır lisans bilgisi ekle; yoksa yeni ekran yapma.

## Ortak kurallar
- Arayüz metinleri Türkçe; mevcut stil kullanılır. Yeni NuGet paketi eklenmez.
- Telif satırı: `© 2026 Muhammed Yusuf Gültekin (MYG TECH)`. Üçüncü taraf telif/lisans bildirimleri silinmez, değiştirilmez.
- Hiçbir belgede veya commit metninde Claude/Anthropic adı geçmez.

## Verify
`dotnet build MYG.VisionQC.slnx -v q -nologo`


## Result (2026-12-24 22:56, sonnet)
Local build: dotnet ok

STATUS: SUCCESS
Files changed: THIRD-PARTY-NOTICES.md (yeni), README.md (Lisans bölümü eklendi), src/MYG.VisionQC.App/MYG.VisionQC.App.csproj (LICENSE ve THIRD-PARTY-NOTICES.md için CopyToPublishDirectory)
Build/Test: `dotnet build MYG.VisionQC.slnx -v q -nologo` başarılı, 0 uyarı, 0 hata.
Remaining:
- OpenCvSharp4.Windows ve Sharp7 görev listesinde olmadığı için lisansları tabloda "doğrulanmadı" yazıyor. Dağıtımdan önce kontrol edilmeli.
- Uygulamada Hakkında penceresi ya da sürüm alanı yok, bu yüzden arayüze lisans satırı eklenmedi.
- `Directory.Packages.props` yok. Sürümler `.csproj` dosyalarından alındı.
