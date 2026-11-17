namespace MYG.VisionQC.Core.Engine;

/// <summary>Operator-cycle state (SPEC S1). Drives the status banner.</summary>
public enum EngineState
{
    /// <summary>HAZIR</summary>
    Ready,
    /// <summary>İŞLEM BAŞLADI</summary>
    Started,
    /// <summary>TARANIYOR</summary>
    Scanning,
    /// <summary>BEKLENİYOR (ExternalQr / ButtonWait)</summary>
    Waiting,
    /// <summary>ONAYLANDI</summary>
    Ok,
    /// <summary>&lt;ROI names&gt; HATASI</summary>
    Nok,
    /// <summary>PARÇA BULUNAMADI</summary>
    NoPart
}
