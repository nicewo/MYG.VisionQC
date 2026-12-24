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
