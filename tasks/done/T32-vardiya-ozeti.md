# Vardiya / gün özeti
model: sonnet
max_turns: 40

Sonuçlar zaten `results.db` içinde (`src/MYG.VisionQC.Core/Engine/ResultLogger.cs`, tablo `results`; her ROI bir satır, aynı çevrimin satırları aynı `ts` değerini taşır).
- Core'a `ResultSummary` ekle: tarih-saat aralığı için çevrim sayısı, OK, NOK, OK yüzdesi ve en çok hata veren 5 ölçüm (ad + adet). Çevrim = aynı `ts`; bir satırı bile `pass=0` ise NOK. Salt okunur bağlantı.
- Ayarlar penceresinin "Tarama Sonuçları" sekmesinin üstüne özet şeridi: aralık seçimi (Bugün, Son 8 saat, Son 7 gün), sayılar, en çok hata verenler, "CSV'ye kaydet".
- Boş veritabanı ve dosya yok durumları hata vermez.
- Testler: geçici veritabanıyla OK/NOK sayımı, sıralama, boş durum.

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MYG.VisionQC.slnx -v q -nologo` ve `dotnet test MYG.VisionQC.slnx --no-build --nologo -v q`


## Result (2026-12-24 21:16, sonnet)
Local build: dotnet ok

Vardiya/gün özeti hazır. Build hatasız, 94 testin hepsi geçti; yeni 4 test de bu sayıya dahil. Arayüzü çalıştırıp görmedim, o yüzden şeridin görünümü doğrulanmadı.
- **Core:** `ResultSummary.Query` salt okunur bağlantıyla verilen aralık için çevrim sayısı, OK, NOK, OK yüzdesi ve en çok hata veren 5 ölçümü (ad + adet) döndürür. Aynı `ts` bir çevrim sayılır, bir satır bile `pass=0` ise NOK olur. Dosya yoksa, veritabanı boşsa veya bir hata çıkarsa boş özet döner. `ResultSummary.WriteCsv` özeti CSV'ye yazar.
- **Zaman karşılaştırması:** `ts` kolonunun ilk 19 karakteri (yerel saat) üzerinden yapılır.
- **Arayüz:** Ayarlar penceresindeki "Tarama Sonuçları" sekmesinin üstüne şerit eklendi. Şeritte Bugün / Son 8 saat / Son 7 gün seçimi, sayılar, en çok hata verenler ve "CSV'ye kaydet" düğmesi var. Şerit her yeni tarama sonrası da yenilenir.
- **README:** Özelliği anlatan bir satır eklendi.
Testler geçici veritabanıyla OK/NOK sayımı, aralık dışı satırı, en çok hata sıralaması ve 5 sınırı, boş veritabanı ve dosya yok durumu, CSV yazmayı kapsıyor. Şerit metinleri doğrudan Türkçe yazıldı, `Loc` anahtarı eklenmedi, bu yüzden EN arayüzde de Türkçe görünür.
STATUS: SUCCESS
Files changed: src/MYG.VisionQC.Core/Engine/ResultSummary.cs (yeni), tests/MYG.VisionQC.Tests/ResultSummaryTests.cs (yeni), src/MYG.VisionQC.App/ViewModels/SettingsViewModel.cs, src/MYG.VisionQC.App/SettingsWindow.xaml, README.md
Build/Test: `dotnet build MYG.VisionQC.slnx -v q -nologo` → 0 hata, 2 eski uyarı; `dotnet test MYG.VisionQC.slnx --no-build --nologo -v q` → 94/94 geçti
Remaining: Şerit arayüzde görsel olarak doğrulanmadı (uygulama çalıştırılmadı). Şerit metinleri `Loc` dışında, doğrudan Türkçe.
