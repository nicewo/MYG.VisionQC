namespace MYG.VisionQC.App;

/// <summary>
/// UI string table (TR default, EN). Banner keys mirror the texts of SPEC S1 / <c>InspectionEngine</c> constants.
/// Missing keys return the key itself.
/// </summary>
public sealed class Loc
{
    private static readonly Dictionary<string, (string Tr, string En)> Table = new()
    {
        ["banner.ready"] = ("HAZIR", "READY"),
        ["banner.started"] = ("İŞLEM BAŞLADI", "PROCESS STARTED"),
        ["banner.scanning"] = ("TARANIYOR", "SCANNING"),
        ["banner.waiting"] = ("BEKLENİYOR", "WAITING"),
        ["banner.ok"] = ("ONAYLANDI", "PASSED"),
        ["banner.nok_suffix"] = ("HATASI", "FAILED"),
        ["banner.nopart"] = ("PARÇA BULUNAMADI", "NO PART FOUND"),

        ["io.status.disconnected"] = ("Çıkış cihazı bağlanamadı (UART/PLC)", "Output device not connected (UART/PLC)"),

        ["ui.no_recipe"] = ("Reçete seçilmedi", "No recipe selected"),
        ["ui.notch_arm"] = ("Sol/Sağ kol", "Left/Right arm"),
        ["ui.camera_placeholder"] = ("Kamera görüntüsü", "Camera view"),
        ["ui.settings_title"] = ("Ayarlar", "Settings"),
        ["ui.settings_stub"] = ("Ayarlar ekranı henüz hazır değil.", "Settings screen is not available yet."),
        ["ui.close"] = ("Kapat", "Close"),
        ["ui.photo"] = ("Fotoğraf", "Photo"),

        ["set.tab.general"] = ("Genel", "General"),
        ["set.tab.rois"] = ("ROI'ler", "ROIs"),
        ["set.tab.cameras"] = ("Kameralar", "Cameras"),
        ["set.tab.plc"] = ("PLC", "PLC"),
        ["set.tab.uart"] = ("UART", "UART"),
        ["set.tab.results"] = ("Sonuçlar", "Results"),
        ["set.save"] = ("Kaydet", "Save"),
        ["set.ok"] = ("Tamam", "OK"),
        ["set.cancel"] = ("İptal", "Cancel"),
        ["set.pw.title"] = ("Yönetici şifresi", "Admin password"),
        ["set.pw.prompt"] = ("Yönetici şifresini girin:", "Enter admin password:"),
        ["set.pw.wrong"] = ("Şifre hatalı.", "Wrong password."),
        ["set.saved"] = ("Ayarlar kaydedildi.", "Settings saved."),
        ["set.saved_reloaded"] = ("Ayarlar kaydedildi; reçete motora yüklendi.", "Settings saved; recipe reloaded in engine."),
        ["set.busy"] = ("Döngü çalışırken kaydedilemez.", "Cannot save while a cycle is running."),
        ["set.recipe"] = ("Düzenlenen reçete", "Recipe being edited"),
        ["set.recipe.active"] = ("Aktif reçete", "Active recipe"),
        ["set.recipe.name"] = ("Yeni / kopya adı", "New / copy name"),
        ["set.recipe.invalid"] = ("Geçersiz reçete adı.", "Invalid recipe name."),
        ["set.recipe.exists"] = ("Bu adda reçete zaten var.", "A recipe with this name already exists."),
        ["set.recipe.new"] = ("Yeni", "New"),
        ["set.recipe.copy"] = ("Kopyala", "Copy"),
        ["set.delays"] = ("Gecikmeler (ms)", "Delays (ms)"),
        ["set.language"] = ("Dil", "Language"),
        ["set.cameramode"] = ("Kamera modu", "Camera mode"),
        ["set.roi.add"] = ("Ekle", "Add"),
        ["set.roi.remove"] = ("Sil", "Remove"),
        ["set.roi.up"] = ("Yukarı", "Up"),
        ["set.roi.down"] = ("Aşağı", "Down"),
        ["set.roi.params"] = ("Parametreler", "Parameters"),
        ["set.param.add"] = ("Parametre ekle", "Add parameter"),
        ["set.param.remove"] = ("Parametre sil", "Remove parameter"),
        ["set.cam.apply"] = ("Tümüne uygula", "Apply to all"),
        ["set.conn.connect"] = ("Bağlan", "Connect"),
        ["set.conn.test"] = ("Test", "Test"),
        ["set.conn.test_ok"] = ("Test yazıldı (tüm çıkışlar kapalı).", "Test written (all outputs off)."),
        ["set.conn.test_fail"] = ("Test başarısız: cihaz bağlı değil.", "Test failed: device not connected."),
        ["set.conn.ok"] = ("Bağlı", "Connected"),
        ["set.conn.down"] = ("Bağlı değil", "Not connected"),
        ["set.conn.disconnect"] = ("Bağlantıyı kes", "Disconnect"),
        ["set.conn.disconnected"] = ("Bağlantı kesildi.", "Disconnected."),
        ["set.plc.live"] = ("Canlı bitler", "Live bits"),
        ["set.plc.out"] = ("Çıkışlar", "Outputs"),
        ["set.plc.in"] = ("Girişler", "Inputs"),
        ["set.plc.lamp"] = ("Lamba", "Lamp"),
        ["set.plc.piston"] = ("Piston", "Piston"),
        ["set.plc.stamp"] = ("Damga", "Stamp"),
        ["set.plc.aux"] = ("Yardımcı", "Aux"),
        ["set.plc.start"] = ("Start", "Start"),
        ["set.plc.reset"] = ("Reset", "Reset"),
        ["set.plc.notconnected"] = ("PLC bağlı değil.", "PLC not connected."),
        ["set.uart.send"] = ("Gönder", "Send"),
        ["set.uart.hex"] = ("HEX", "HEX"),
        ["set.uart.sendbox"] = ("Gönderilecek veri", "Data to send"),
        ["set.uart.receive"] = ("Alınan veri (son 50 satır)", "Received data (last 50 lines)"),
        ["set.uart.clear"] = ("Temizle", "Clear"),
        ["set.uart.notenabled"] = ("UART etkin değil.", "UART is not enabled."),
        ["set.uart.notconnected"] = ("UART bağlı değil.", "UART not connected."),
        ["set.uart.badhex"] = ("Geçersiz HEX verisi.", "Invalid HEX data."),
        ["set.uart.sent"] = ("Gönderildi.", "Sent."),
        ["ui.roi_edit"] = ("ROI Düzenle", "Edit ROIs"),
        ["ui.roi_edit_done"] = ("ROI Düzenlemeyi Bitir", "Finish ROI Editing"),
        ["ui.roi_save_title"] = ("ROI değişiklikleri", "ROI changes"),
        ["ui.roi_save_confirm"] = ("ROI değişiklikleri aktif reçeteye kaydedilsin mi?", "Save ROI changes to the active recipe?"),
        ["ui.roi_save_busy"] = ("Döngü çalışırken kaydedilemez.", "Cannot save while a cycle is running."),
        ["ui.roi_save_failed"] = ("Reçete kaydedilemedi", "Could not save recipe"),
        ["set.res.refresh"] = ("Yenile", "Refresh"),
        ["set.res.openlog"] = ("Log dosyasını aç", "Open log file"),
        ["set.res.nolog"] = ("Bugüne ait log dosyası yok.", "No log file for today."),
        ["set.col.name"] = ("Ad", "Name"),
        ["set.col.camera"] = ("Kamera", "Camera"),
        ["set.col.function"] = ("Fonksiyon", "Function"),
        ["set.col.threshold"] = ("Eşik", "Threshold"),
        ["set.col.min"] = ("Min", "Min"),
        ["set.col.max"] = ("Max", "Max"),
        ["set.col.stop"] = ("Dur", "Stop"),
        ["set.col.id"] = ("No", "Id"),
        ["set.col.time"] = ("Zaman", "Time"),
        ["set.col.roi"] = ("ROI", "ROI"),
        ["set.col.value"] = ("Değer", "Value"),
        ["set.col.pass"] = ("Sonuç", "Pass"),
        ["set.col.key"] = ("Anahtar", "Key"),
        ["set.col.val"] = ("Değer", "Value"),
    };

    /// <summary>"tr" or "en" (AppSettings.Language). Anything else falls back to TR.</summary>
    public static string Language { get; set; } = "tr";

    /// <summary>Instance accessor: <c>Loc.Instance["banner.ready"]</c>.</summary>
    public static Loc Instance { get; } = new();

    public string this[string key] => T(key);

    public static string T(string key)
    {
        if (!Table.TryGetValue(key, out var entry))
            return key;

        return string.Equals(Language, "en", StringComparison.OrdinalIgnoreCase) ? entry.En : entry.Tr;
    }
}
