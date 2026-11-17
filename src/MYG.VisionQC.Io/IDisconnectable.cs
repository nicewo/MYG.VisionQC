namespace MYG.VisionQC.Io;

/// <summary>Device whose link can be closed manually (Settings → Disconnect).</summary>
public interface IDisconnectable
{
    void Disconnect();
}
