# Çökme kaydı
model: haiku
max_turns: 15

Program çökünce iz bırakmıyor. `src/MYG.VisionQC.App/Services/CrashLog.cs` dosyasını aşağıdaki kodla oluştur (NAMESPACE = `MYG.VisionQC.App.Services`):

```csharp
using System.IO;
using System.Windows;

namespace MYG.VisionQC.App.Services;

/// <summary>Yakalanmayan hataları crash.log'a yazar. Arayüz hatasında program açık kalır.</summary>
internal static class CrashLog
{
    private static readonly object Gate = new();
    private static string _file = "";

    public static void Install(Application app, string folder)
    {
        _file = Path.Combine(folder, "crash.log");
        app.DispatcherUnhandledException += (_, e) => { Write("Arayüz", e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("Program", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Write("Görev", e.Exception); e.SetObserved(); };
    }

    private static void Write(string source, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                if (File.Exists(_file) && new FileInfo(_file).Length > 1_000_000) File.Move(_file, _file + ".old", true);
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{source}] {ex}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
```

`src/MYG.VisionQC.App/App.xaml.cs` içinde `OnStartup`'ta `base.OnStartup(e);` satırından hemen sonra `CrashLog.Install(this, <klasör>);` çağır. Klasör: `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYG", "VisionQC")`

Başka dosyaya dokunma.

## Ortak kurallar
- Arayüz metinleri Türkçe, mevcut tema ve stil kaynakları kullanılır. Yeni NuGet paketi yalnız görev açıkça isterse.
- Kayıtlı ayar ve dosya biçimleri geriye uyumlu kalır (yeni alanlar isteğe bağlı).
- Yeni mantık arayüzden ayrı bir sınıfta olur ve test edilir.
- Kullanıcıya görünen yeni özellik README'ye 1-2 satırla eklenir. Uydurma teknik veri (register, sipariş no, arıza kodu) yazılmaz.

## Verify
`dotnet build MYG.VisionQC.slnx -v q -nologo` ve `dotnet test MYG.VisionQC.slnx --no-build --nologo -v q`


## Result (2026-12-24 21:15, haiku)
Local build: dotnet ok

Çökme kaydı eklendi: `CrashLog.cs` oluşturuldu ve `App.OnStartup` içinde `base.OnStartup(e)` satırından hemen sonra çağrılıyor. Build temiz (0 hata; test projesindeki 2 uyarı bu değişiklikten önce de vardı), 90/90 test geçti.
Değişiklikler:
- `src/MYG.VisionQC.App/Services/CrashLog.cs`: verilen kod aynen eklendi.
- `src/MYG.VisionQC.App/App.xaml.cs`: `CrashLog.Install(this, ...)` çağrısı eklendi. Klasör `%LOCALAPPDATA%\MYG\VisionQC`.
Kararlar ve notlar:
- Proje SDK-style olduğu için `<Compile Include>` eklenmedi.
- Task "başka dosyaya dokunma" dediği için README'ye satır eklenmedi ve `CrashLog` için birim test yazılmadı. Ortak kurallar bunları istiyor; isterseniz ayrı bir görev olarak eklenebilir. Test için App projesine (WPF) bağımlı bir test projesi gerekir.
- `docs/AUDIT.md` yok; repo durumu temizdi.
- Çalışma zamanında çökme davranışı (crash.log'un gerçekten yazılması) donanımda ya da çalışan uygulamada denenmedi: donanımda doğrulanmadı.
STATUS: SUCCESS
Files changed: src/MYG.VisionQC.App/Services/CrashLog.cs (yeni), src/MYG.VisionQC.App/App.xaml.cs
Build/Test: `dotnet build MYG.VisionQC.slnx -v q -nologo` → 0 hata, 2 uyarı (mevcut, tests/EngineTests.cs); `dotnet test MYG.VisionQC.slnx --no-build --nologo -v q` → 90 başarılı, 0 başarısız
Remaining: Çalışma zamanında crash.log yazımı donanımda/çalışan uygulamada doğrulanmadı (donanımda doğrulanmadı). README satırı ve CrashLog birim testleri bu görevin dosya kapsamı dışında kaldı.
