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
        ["ui.camera_placeholder"] = ("Kamera görüntüsü", "Camera view"),
        ["ui.settings_title"] = ("Ayarlar", "Settings"),
        ["ui.settings_stub"] = ("Ayarlar ekranı henüz hazır değil.", "Settings screen is not available yet."),
        ["ui.close"] = ("Kapat", "Close"),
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
